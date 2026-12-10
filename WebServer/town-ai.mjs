import { createServer } from 'node:http';
import { pathToFileURL } from 'node:url';

const route = '/api/town-ai/chat/completions';
const maxBytes = 64 * 1024;
const maxCallsPerMinute = 24;
const maxConcurrent = 4;
const upstreamUrl = 'https://api.openai.com/v1/chat/completions';

function send(response, status, body) {
    if (response.destroyed) return;
    response.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' });
    response.end(JSON.stringify(body));
}

function fail(response, status, message) {
    send(response, status, { error: { message } });
}

export function createTownAiServer({ apiKey, requestOpenAI = fetch }) {
    if (!apiKey?.trim()) throw new Error('Set OPENAI_API_KEY in the server environment.');
    let activeCalls = 0;
    let recentCalls = [];

    return createServer({ requestTimeout: 15_000, headersTimeout: 10_000 }, async (request, response) => {
        if (request.url !== route) return fail(response, 404, 'AI route not found.');
        if (request.method !== 'POST') return fail(response, 405, 'Only POST is supported.');
        if (request.headers['content-type']?.split(';')[0].trim().toLowerCase() !== 'application/json')
            return fail(response, 415, 'Expected application/json.');
        if (Number(request.headers['content-length']) > maxBytes)
            return fail(response, 413, 'Dialogue input is too large.');

        let payload;
        try {
            const chunks = [];
            let size = 0;
            for await (const chunk of request.iterator({ destroyOnReturn: false })) {
                size += chunk.length;
                if (size > maxBytes) {
                    request.resume();
                    return fail(response, 413, 'Dialogue input is too large.');
                }
                chunks.push(chunk);
            }
            payload = JSON.parse(Buffer.concat(chunks).toString('utf8'));
        } catch {
            return fail(response, 400, 'Invalid JSON.');
        }

        const messages = payload?.messages;
        if (!Array.isArray(messages) || messages.length !== 2 ||
            !messages.every((message, index) => message?.role === (index === 0 ? 'system' : 'user') &&
                typeof message.content === 'string' && message.content.trim()))
            return fail(response, 400, 'Expected a system message and a user message.');

        const now = Date.now();
        recentCalls = recentCalls.filter(time => time > now - 60_000);
        if (activeCalls >= maxConcurrent || recentCalls.length >= maxCallsPerMinute)
            return fail(response, 429, 'Site AI is busy. Try again in a moment.');

        const ping = messages[0].content === 'Reply with OK.' && messages[1].content === 'Ping';
        const data = {
            model: 'gpt-6-luna',
            messages: messages.map(({ role, content }) => ({ role, content })),
            reasoning_effort: ping ? 'none' : (payload.reasoning_effort === 'medium' ? 'medium' : 'low'),
            max_completion_tokens: ping ? 64 : 2048,
        };

        const abort = new AbortController();
        const timeout = setTimeout(() => abort.abort(), 32_000);
        const onClose = () => { if (!response.writableEnded) abort.abort(); };
        response.on('close', onClose);
        if (response.destroyed) abort.abort();
        recentCalls.push(now);
        activeCalls++;
        try {
            const upstream = await requestOpenAI(upstreamUrl, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${apiKey.trim()}` },
                body: JSON.stringify(data),
                redirect: 'error',
                signal: abort.signal,
            });
            if (!upstream.ok) {
                await upstream.body?.cancel();
                return fail(response, upstream.status, `OpenAI returned HTTP ${upstream.status}.`);
            }
            const result = await upstream.json();
            return send(response, 200, {
                choices: [{ message: { content: result.choices?.[0]?.message?.content ?? '' } }],
                usage: result.usage,
            });
        } catch {
            return fail(response, abort.signal.aborted ? 504 : 502, abort.signal.aborted
                ? 'The AI provider timed out.' : 'Could not reach the AI provider.');
        } finally {
            clearTimeout(timeout);
            response.off('close', onClose);
            activeCalls--;
        }
    });
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
    const port = Number(process.env.PORT ?? 8787);
    const server = createTownAiServer({ apiKey: process.env.OPENAI_API_KEY });
    server.listen(port, '127.0.0.1', () => console.log(`Town AI listening on 127.0.0.1:${port}`));
}
