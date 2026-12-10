# 宝塔部署 Unity Web 试玩版

## 网页文件

把 `Builds/Web` 下的文件上传到宝塔站点根目录，使域名能直接访问 `index.html`。启用站点 HTTPS。若 Unity 输出了 `.br` 或 `.gz` 文件，按构建时的压缩方式配置 Nginx 响应头。首次验证也可以在 Unity 的 Web 播放器设置中关闭压缩后重新构建。[Unity Web 服务器配置](https://docs.unity.com/en-us/engine/6000.3/manual/platform-specific/webgl/building-distribution/deploying)

随本次试玩包生成的 `.unityweb` 文件启用了 Unity 解压缩回退，可以直接作为静态文件上传。请一并保留包内的 Noto Sans CJK 字体许可说明。

静态文件即可运行离线剧情。网页的 AI 设置会使用同一域名下的 `/api/town-ai/chat/completions`，并在连接失败时回退到本地内容。

## 启用服务器 AI

1. 把本目录的 `town-ai.mjs` 放在**站点公开目录之外**，用 Node.js 22 或更新版本运行 `node town-ai.mjs`。在宝塔服务的环境变量中配置 `OPENAI_API_KEY`。程序默认只监听 `127.0.0.1:8787`。
2. 在宝塔 Nginx 站点的 `server` 块内加入下面的配置。把密码文件路径换成服务器上的实际路径。试玩站点使用 HTTPS 和站点登录保护，浏览器首次打开游戏页面时登录一次，游戏会沿用同一域名的身份验证。公开分享离线版时，可以保持静态文件公开并省略 AI 反代。

   ```nginx
   auth_basic "Town Prototype";
   auth_basic_user_file /etc/nginx/town-preview.htpasswd;

   location = /api/town-ai/chat/completions {
       auth_basic "Town Prototype";
       auth_basic_user_file /etc/nginx/town-preview.htpasswd;
       client_max_body_size 64k;
       proxy_pass http://127.0.0.1:8787;
       proxy_read_timeout 36s;
   }
   ```

3. 确认手机能打开网站，再进游戏 **AI 设置 → 测试连接**。成功后开启实时 AI 并保存。服务端固定使用 `gpt-6-luna`，应用网页选的低或中推理档，限制每分钟 24 次、同时 4 条请求。实际消费仍由 API 项目和 API 密钥的限额管理。
