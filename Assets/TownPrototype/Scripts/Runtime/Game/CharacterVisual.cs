using System;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>Animation modes. Keep the existing order: the number is sent to an Animator's "Activity" parameter.</summary>
    public enum AnimMode { Idle, Walk, Hammer, Work, Sweep, Water, Read, Talk, Worried, Proud, Eat, Hoe, File, Dig, Prune, Graft, Ledger, Post, Carry, Ride }

    /// <summary>
    /// Procedural animation for the low-poly residents. It drives child transforms named Rig_Body, Rig_Head,
    /// Rig_ArmL, Rig_ArmR, Rig_LegL, Rig_LegR (found automatically), the face parts EyeL/EyeR/BrowL/BrowR/Mouth
    /// (optional), and the held-prop roots it is given by NpcAgent.
    ///
    /// Work animations reach for a work target (the anvil face, a rose stem, the ledger page): the arm is aimed so
    /// the held prop's "Contact" point lands exactly on the target at the moment of contact, and the character
    /// takes a small step if the target is out of reach. ContactPulse fires at each contact (sparks, clippings).
    ///
    /// When you replace a Visual_* prefab with a real model, either keep the rig names or add an Animator:
    /// with an Animator this component only forwards "Speed" (float) and "Activity" (int) and keeps props in the hands.
    /// </summary>
    public class CharacterVisual : MonoBehaviour
    {
        [Header("Rig (found by name)")]
        public Transform body;
        public Transform head;
        public Transform armL;
        public Transform armR;
        public Transform legL;
        public Transform legR;
        [Tooltip("Right-hand prop attachment (Socket_HandR).")]
        public Transform handSocket;
        [Tooltip("Left-hand prop attachment (Socket_HandL).")]
        public Transform handSocketL;

        [Header("Face (optional, found by name)")]
        public Transform eyeL;
        public Transform eyeR;
        public Transform browL;
        public Transform browR;
        public Transform mouth;

        [Header("Motion")]
        public float walkCycleSpeed = 9f;
        [Tooltip("Random offset so residents don't move in lockstep.")]
        public float phaseOffset;
        [Tooltip("How far (m) the character may shuffle to bring a work target into reach.")]
        public float maxReachStep = 0.45f;
        [Tooltip("Seconds to blend from one animation to the next.")]
        public float blendTime = 0.25f;

        /// <summary>World position of each contact (hammer on anvil, shears closing, trowel in soil).</summary>
        public event Action<Vector3> ContactPulse;

        public AnimMode Mode => mode;
        public Transform HandSocket => handSocket;
        public Transform HandSocketL => handSocketL;
        /// <summary>Applied on top of rootRestPos (used when seated on a pony mount so UpdateReach never overwrites it).</summary>
        [NonSerialized] public Vector3 seatOffset;

        AnimMode mode = AnimMode.Idle;
        float speedFactor = 1f;
        float t;
        Animator animator;
        bool animatorChecked, hasSpeedParam, hasActivityParam;

        Quaternion bodyRest, headRest, armLRest, armRRest, legLRest, legRRest;
        Vector3 bodyRestPos, rootRestPos;
        Vector3 eyeLScale, eyeRScale, browLPos, browRPos, mouthScale;
        Quaternion browLRot, browRRot;
        bool cached;

        // Blending between modes.
        float blend = 1f;
        Quaternion fromBody, fromHead, fromArmL, fromArmR, fromLegL, fromLegR;
        Vector3 fromBodyPos;

        // Targets and props.
        Transform workTarget;
        Vector3? lookPoint;
        Transform propsR, propsL;
        Vector3 contactR, contactL;
        Transform snipR;
        bool carrying;
        Vector3 reachShift;
        float lookYaw, lookPitch;
        float blinkTimer = 2f, blinkClock;
        float lastCycle;

        void Awake()
        {
            AutoAssign();
            animator = GetComponentInChildren<Animator>();
            CacheRest();
            if (phaseOffset == 0f) phaseOffset = UnityEngine.Random.Range(0f, 10f);
        }

        public void AutoAssign()
        {
            if (body == null) body = FindDeep(transform, "Rig_Body");
            if (head == null) head = FindDeep(transform, "Rig_Head");
            if (armL == null) armL = FindDeep(transform, "Rig_ArmL");
            if (armR == null) armR = FindDeep(transform, "Rig_ArmR");
            if (legL == null) legL = FindDeep(transform, "Rig_LegL");
            if (legR == null) legR = FindDeep(transform, "Rig_LegR");
            if (handSocket == null) handSocket = FindDeep(transform, "Socket_HandR");
            if (handSocketL == null) handSocketL = FindDeep(transform, "Socket_HandL");
            if (eyeL == null) eyeL = FindDeep(transform, "EyeL");
            if (eyeR == null) eyeR = FindDeep(transform, "EyeR");
            if (browL == null) browL = FindDeep(transform, "BrowL");
            if (browR == null) browR = FindDeep(transform, "BrowR");
            if (mouth == null) mouth = FindDeep(transform, "Mouth");
        }

        void CacheRest()
        {
            bodyRest = body ? body.localRotation : Quaternion.identity;
            bodyRestPos = body ? body.localPosition : Vector3.zero;
            headRest = head ? head.localRotation : Quaternion.identity;
            armLRest = armL ? armL.localRotation : Quaternion.identity;
            armRRest = armR ? armR.localRotation : Quaternion.identity;
            legLRest = legL ? legL.localRotation : Quaternion.identity;
            legRRest = legR ? legR.localRotation : Quaternion.identity;
            rootRestPos = transform.localPosition;
            eyeLScale = eyeL ? eyeL.localScale : Vector3.one;
            eyeRScale = eyeR ? eyeR.localScale : Vector3.one;
            browLPos = browL ? browL.localPosition : Vector3.zero;
            browRPos = browR ? browR.localPosition : Vector3.zero;
            browLRot = browL ? browL.localRotation : Quaternion.identity;
            browRRot = browR ? browR.localRotation : Quaternion.identity;
            mouthScale = mouth ? mouth.localScale : Vector3.one;
            fromBody = bodyRest;
            fromBodyPos = bodyRestPos;
            fromHead = headRest;
            fromArmL = armLRest;
            fromArmR = armRRest;
            fromLegL = legLRest;
            fromLegR = legRRest;
            cached = true;
        }

        // ------------------------------------------------------------------ API used by NpcAgent

        public void SetMode(AnimMode newMode, float speed = 1f)
        {
            speedFactor = Mathf.Clamp(speed, 0.5f, 2.5f);
            if (newMode == mode) return;
            mode = newMode;
            if (!cached) return;
            fromBody = body ? body.localRotation : Quaternion.identity;
            fromBodyPos = body ? body.localPosition : Vector3.zero;
            fromHead = head ? head.localRotation : Quaternion.identity;
            fromArmL = armL ? armL.localRotation : Quaternion.identity;
            fromArmR = armR ? armR.localRotation : Quaternion.identity;
            fromLegL = legL ? legL.localRotation : Quaternion.identity;
            fromLegR = legR ? legR.localRotation : Quaternion.identity;
            blend = 0f;
        }

        /// <summary>The point work animations reach for (child "WorkTarget" of a LocationAnchor). Null clears it.</summary>
        public void SetWorkTarget(Transform target) => workTarget = target;

        /// <summary>Where the head should look (a conversation partner). Null lets the animation decide.</summary>
        public void SetLookPoint(Vector3? point) => lookPoint = point;

        /// <summary>Objects that follow the hand sockets every frame (NpcAgent's HeldProps and HeldPropsL).</summary>
        public void AttachProps(Transform right, Transform left)
        {
            propsR = right;
            propsL = left;
        }

        /// <summary>Contact points of the visible props, in hand-socket space, and the shears' moving blade if any.</summary>
        public void SetPropContacts(Vector3 rightContact, Vector3 leftContact, Transform snipPart, bool carryingWhileWalking)
        {
            contactR = rightContact;
            contactL = leftContact;
            snipR = snipPart;
            carrying = carryingWhileWalking;
        }

        // ------------------------------------------------------------------ animation

        void LateUpdate()
        {
            if (!cached) CacheRest();
            float dt = Time.deltaTime;
            t += dt;
            float time = t + phaseOffset;

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                if (!animatorChecked) CheckAnimatorParameters();
                if (hasSpeedParam) animator.SetFloat("Speed", mode == AnimMode.Walk ? speedFactor : 0f);
                if (hasActivityParam) animator.SetInteger("Activity", (int)mode);
                FollowProps();
                return;
            }

            blend = blendTime <= 0f ? 1f : Mathf.Min(1f, blend + dt / blendTime);
            float w = Mathf.SmoothStep(0f, 1f, blend);

            var p = new PoseFrame();
            ComputeBasePose(ref p, time);

            // Reach: shuffle so the work target is within arm's length at the moment of contact.
            UpdateReach(p, dt);

            // Body and legs first (arms are solved against the real shoulder positions).
            ApplyBody(p, w);
            ComputeArms(ref p, time);
            if (armL) armL.localRotation = Quaternion.Slerp(fromArmL, p.armL, w);
            if (armR) armR.localRotation = Quaternion.Slerp(fromArmR, p.armR, w);
            ApplyHead(p, w, dt, time);
            ApplyFace(p, dt, time);
            if (snipR) snipR.localRotation = Quaternion.Euler(0f, p.snip, 0f);
            FollowProps();

            if (p.pulse && w >= 1f) ContactPulse?.Invoke(p.pulseAt);
        }

        struct PoseFrame
        {
            public float bodyX, bodyY, bodyZ, bob, hipX;
            public float headX, headY, headZ;
            public float aLX, aLZ, aRX, aRZ;
            public float lLX, lRX, lLZ, lRZ;
            public Quaternion armL, armR;
            // Work-target solving.
            public bool solveR, solveL;
            public Vector3 targetR, targetL;
            public float windR, windL, rollR;
            public bool reach;
            public float contactLean;
            public bool lookAtWork;
            // Face.
            public float browUp, browWorry, mouthOpen, smile;
            public float snip;
            public bool pulse;
            public Vector3 pulseAt;
        }

        void ComputeBasePose(ref PoseFrame p, float time)
        {
            // Idle by default: breathing, weight shifts, glances around.
            p.bodyX = Mathf.Sin(time * 1.6f) * 1.0f;
            p.bodyZ = Mathf.Sin(time * 0.55f) * 1.8f;
            p.hipX = Mathf.Sin(time * 0.55f) * 0.012f;
            p.bob = Mathf.Sin(time * 1.6f) * 0.004f;
            p.headX = (Mathf.PerlinNoise(time * 0.21f, 7.3f) - 0.5f) * 12f;
            p.headY = (Mathf.PerlinNoise(time * 0.17f, 1.1f) - 0.5f) * 50f;
            p.headZ = Mathf.Sin(time * 0.55f) * -1.5f;
            p.aLX = Mathf.Sin(time * 1.3f) * 3f;
            p.aRX = -Mathf.Sin(time * 1.3f) * 3f;
            p.aLZ = -4f;
            p.aRZ = 4f;
            p.smile = 0.3f;

            bool hasTarget = workTarget != null;
            switch (mode)
            {
                case AnimMode.Walk:
                {
                    float c = time * walkCycleSpeed * speedFactor;
                    float s = Mathf.Sin(c);
                    p.lLX = s * 30f;
                    p.lRX = -s * 30f;
                    p.aLX = -s * 24f;
                    p.aRX = carrying ? -18f + s * 5f : s * 24f;
                    p.aLZ = -5f;
                    p.aRZ = carrying ? 2f : 5f;
                    p.bob = Mathf.Abs(Mathf.Cos(c)) * 0.04f;
                    p.bodyX = 4f;
                    p.bodyY = s * 6f;
                    p.bodyZ = s * 2f;
                    p.hipX = 0f;
                    p.headX = -2f;
                    p.headY = -s * 5f;
                    p.headZ = -s * 1.5f;
                    break;
                }
                case AnimMode.Talk:
                {
                    float g1 = Mathf.PerlinNoise(time * 1.1f, 2.2f);
                    float g2 = Mathf.PerlinNoise(time * 0.9f, 5.7f);
                    p.headX = Mathf.Sin(time * 3.1f) * 3f + (g1 - 0.5f) * 8f;
                    p.headY = 0f;
                    p.aRX = -20f - g1 * 45f;
                    p.aRZ = -6f - g2 * 12f;
                    p.aLX = -8f - g2 * 28f;
                    p.aLZ = 4f + g1 * 10f;
                    p.bodyZ = Mathf.Sin(time * 0.8f) * 2f;
                    p.browUp = g1 * 0.8f;
                    p.mouthOpen = Mathf.Clamp01(Mathf.Sin(time * 11f) * 0.5f + 0.5f) * Mathf.PerlinNoise(time * 2.3f, 9f) * 1.6f;
                    p.smile = 0.5f;
                    break;
                }
                case AnimMode.Hammer:
                {
                    // 1.2 strikes per second: raise, accelerate down, contact (sparks), small rebound.
                    float cycle = Mathf.Repeat(time * 1.2f, 1f);
                    const float strikeStart = 0.5f, contact = 0.68f, hold = 0.74f;
                    float wind;
                    if (cycle < strikeStart) wind = Mathf.Lerp(-8f, -105f, Ease(cycle / strikeStart));
                    else if (cycle < contact) { float k = (cycle - strikeStart) / (contact - strikeStart); wind = Mathf.Lerp(-105f, 0f, k * k); }
                    else if (cycle < hold) wind = 0f;
                    else wind = Mathf.Lerp(0f, -8f, Ease((cycle - hold) / (1f - hold)));
                    float raise = Mathf.Clamp01(wind / -105f);
                    p.bodyX = Mathf.Lerp(10f, 3f, raise);
                    p.bodyY = -raise * 7f;
                    p.contactLean = 10f;
                    p.lLX = -10f;
                    p.lRX = 7f;
                    p.headX = 18f - raise * 6f;
                    p.headY = 0f;
                    p.aRX = -30f + wind;
                    p.aLX = -45f;
                    p.aLZ = 12f;
                    p.windR = wind;
                    p.rollR = raise * 24f; // swing out to the side so the raised hammer clears the head
                    p.windL = Mathf.Sin(time * 2.4f) * 3f;
                    p.solveR = hasTarget;
                    p.solveL = hasTarget;
                    p.reach = hasTarget;
                    p.lookAtWork = hasTarget;
                    p.browWorry = 0.2f;
                    p.smile = 0f;
                    bool crossed = lastCycle < contact && cycle >= contact;
                    lastCycle = cycle;
                    p.pulse = crossed;
                    if (hasTarget)
                    {
                        p.targetR = workTarget.position;
                        p.targetL = workTarget.position - workTarget.right * 0.2f + Vector3.up * 0.01f;
                    }
                    break;
                }
                case AnimMode.File:
                {
                    float s = Mathf.Sin(time * 5f);
                    p.bodyX = 12f;
                    p.contactLean = 12f;
                    p.headX = 18f;
                    p.headY = 0f;
                    p.aRX = -55f + s * 9f;
                    p.aRZ = -10f;
                    p.aLX = -50f;
                    p.aLZ = 14f;
                    p.lLX = -6f;
                    p.lRX = 4f;
                    if (hasTarget)
                    {
                        p.solveR = true;
                        p.solveL = true;
                        p.targetR = workTarget.position + workTarget.forward * (s * 0.07f) + Vector3.up * 0.02f;
                        p.targetL = workTarget.position - workTarget.right * 0.18f;
                        p.windR = 0f;
                        p.lookAtWork = true;
                    }
                    p.smile = 0.1f;
                    break;
                }
                case AnimMode.Work:
                    p.aLX = -55f + Mathf.Sin(time * 6f) * 12f;
                    p.aRX = -55f - Mathf.Sin(time * 6f) * 12f;
                    p.bodyX = 9f;
                    p.headX = 14f;
                    p.headY = 0f;
                    break;
                case AnimMode.Dig:
                {
                    // Bent over the bed: trowel digs in, lifts, digs again a little further along.
                    float cycle = Mathf.Repeat(time * 0.9f, 1f);
                    float dig = cycle < 0.35f ? Mathf.Lerp(-30f, 0f, Ease(cycle / 0.35f)) : cycle < 0.55f ? 0f : Mathf.Lerp(0f, -30f, Ease((cycle - 0.55f) / 0.45f));
                    p.bodyX = 34f;
                    p.contactLean = 34f;
                    p.bob = -0.05f;
                    p.lLX = -14f;
                    p.lRX = 10f;
                    p.headX = 12f;
                    p.headY = 0f;
                    p.aRX = -40f + dig;
                    p.aLX = -45f;
                    if (hasTarget)
                    {
                        float along = (Mathf.PerlinNoise(Mathf.Floor(time * 0.9f) * 0.37f, 3.3f) - 0.5f) * 0.3f;
                        p.solveR = true;
                        p.solveL = true;
                        p.targetR = workTarget.position + workTarget.right * along;
                        p.targetL = workTarget.position - workTarget.right * 0.22f + Vector3.up * 0.05f;
                        p.windR = dig;
                        p.reach = true;
                        p.lookAtWork = true;
                    }
                    bool crossed = lastCycle < 0.35f && cycle >= 0.35f;
                    lastCycle = cycle;
                    p.pulse = crossed;
                    p.smile = 0.4f;
                    break;
                }
                case AnimMode.Prune:
                {
                    // Left hand steadies a stem, right hand moves the shears to a spot and snips.
                    float cycle = Mathf.Repeat(time * 0.6f, 1f);
                    int cut = Mathf.FloorToInt(time * 0.6f);
                    float lateral = (Mathf.PerlinNoise(cut * 0.61f, 1.7f) - 0.5f) * 0.26f;
                    float height = (Mathf.PerlinNoise(cut * 0.43f, 8.1f) - 0.5f) * 0.18f;
                    p.bodyX = 9f;
                    p.contactLean = 9f;
                    p.headX = 14f;
                    p.headY = 0f;
                    p.lLX = -6f;
                    p.lRX = 3f;
                    p.aRX = -45f;
                    p.aLX = -40f;
                    float open = cycle < 0.55f ? 1f : cycle < 0.66f ? 1f - (cycle - 0.55f) / 0.11f : cycle < 0.8f ? 0f : (cycle - 0.8f) / 0.2f;
                    p.snip = Mathf.Lerp(0f, 28f, open);
                    if (hasTarget)
                    {
                        p.solveR = true;
                        p.solveL = true;
                        Vector3 spot = workTarget.position + workTarget.right * lateral + Vector3.up * height;
                        p.targetR = spot;
                        p.targetL = spot - workTarget.right * 0.12f - Vector3.up * 0.1f;
                        p.windR = cycle < 0.3f ? Mathf.Lerp(-14f, 0f, Ease(cycle / 0.3f)) : 0f;
                        p.reach = true;
                        p.lookAtWork = true;
                    }
                    bool crossed = lastCycle < 0.66f && cycle >= 0.66f;
                    lastCycle = cycle;
                    p.pulse = crossed;
                    p.smile = 0.6f;
                    break;
                }
                case AnimMode.Graft:
                {
                    // Wrapping binding around the stem: the right hand circles it, the left holds the stock.
                    float a = time * 4.5f;
                    p.bodyX = 10f;
                    p.contactLean = 10f;
                    p.headX = 16f;
                    p.headY = 0f;
                    p.aRX = -50f + Mathf.Sin(a) * 8f;
                    p.aLX = -45f;
                    p.aLZ = 10f;
                    if (hasTarget)
                    {
                        Vector3 stem = workTarget.position;
                        p.solveR = true;
                        p.solveL = true;
                        p.targetR = stem + workTarget.right * (Mathf.Cos(a) * 0.06f) + workTarget.forward * (Mathf.Sin(a) * 0.05f) + Vector3.up * (0.04f + Mathf.Sin(time * 0.7f) * 0.03f);
                        p.targetL = stem - Vector3.up * 0.1f - workTarget.right * 0.05f;
                        p.reach = true;
                        p.lookAtWork = true;
                    }
                    p.browWorry = 0.15f;
                    p.smile = 0.2f;
                    break;
                }
                case AnimMode.Ledger:
                {
                    // Writes along the ledger lines; every few seconds pushes his glasses up and looks over the shop.
                    float cycle = Mathf.Repeat(time / 7f, 1f);
                    bool glasses = cycle > 0.82f && cycle < 0.94f;
                    bool lookUp = cycle > 0.94f || cycle < 0.04f;
                    float line = Mathf.Repeat(time * 0.35f, 1f);
                    int lineIndex = Mathf.FloorToInt(time * 0.35f) % 5;
                    p.bodyX = lookUp ? 4f : 13f;
                    p.contactLean = 13f;
                    p.headX = lookUp ? -4f : glasses ? 6f : 20f;
                    p.headY = lookUp ? Mathf.Sin(time * 0.9f) * 25f : 0f;
                    p.aRX = -50f;
                    p.aLX = -40f;
                    p.aLZ = 10f;
                    if (hasTarget)
                    {
                        p.solveR = true;
                        p.solveL = !glasses;
                        float x = Mathf.Lerp(-0.07f, 0.08f, line);
                        float lift = line > 0.92f || lookUp ? 0.03f : Mathf.Abs(Mathf.Sin(time * 14f)) * 0.006f;
                        p.targetR = workTarget.position + workTarget.right * x - workTarget.forward * (0.04f * lineIndex - 0.08f) + Vector3.up * lift;
                        p.targetL = workTarget.position - workTarget.right * 0.24f + workTarget.forward * 0.02f;
                        p.reach = true;
                        p.lookAtWork = !lookUp;
                    }
                    if (glasses && head != null)
                    {
                        p.solveL = true;
                        p.targetL = head.position + head.forward * 0.26f + head.up * 0.04f;
                    }
                    p.smile = 0.3f;
                    break;
                }
                case AnimMode.Post:
                    p.aRX = -150f + Mathf.Sin(time * 3f) * 4f;
                    p.aRZ = -6f;
                    p.aLX = -110f;
                    p.aLZ = 8f;
                    p.bodyX = -3f;
                    p.headX = -14f;
                    p.headY = 0f;
                    break;
                case AnimMode.Sweep:
                    p.aLX = -35f;
                    p.aRX = -35f;
                    p.aLZ = Mathf.Sin(time * 3f) * 18f;
                    p.aRZ = Mathf.Sin(time * 3f) * 18f;
                    p.bodyY = Mathf.Sin(time * 3f) * 12f;
                    p.bodyX = 6f;
                    p.headX = 8f;
                    p.headY = -Mathf.Sin(time * 3f) * 6f;
                    break;
                case AnimMode.Water:
                    p.aRX = -70f + Mathf.Sin(time * 1.5f) * 6f;
                    p.aLX = -12f;
                    p.bodyX = 6f;
                    p.headX = 12f;
                    p.headY = 0f;
                    p.smile = 0.5f;
                    break;
                case AnimMode.Read:
                {
                    float turn = Mathf.Repeat(time / 6f, 1f);
                    p.aLX = -70f;
                    p.aRX = turn > 0.9f ? -95f : -70f;
                    p.aLZ = 12f;
                    p.aRZ = turn > 0.9f ? -24f : -12f;
                    p.headX = 18f + Mathf.Sin(time * 0.5f) * 2f;
                    p.headY = 0f;
                    p.browUp = 0.3f;
                    break;
                }
                case AnimMode.Worried:
                    p.headX = 16f;
                    p.headY = (Mathf.PerlinNoise(time * 0.3f, 4f) - 0.5f) * 30f;
                    p.headZ = Mathf.Sin(time * 1.2f) * 5f;
                    p.aLX = -32f;
                    p.aRX = -32f;
                    p.aLZ = 20f;
                    p.aRZ = -20f;
                    p.bodyX = 5f;
                    p.bob += Mathf.Max(0f, Mathf.Sin(time * 0.4f)) * -0.012f;
                    p.browWorry = 1f;
                    p.smile = -0.6f;
                    break;
                case AnimMode.Proud:
                    p.aRX = -100f + Mathf.Sin(time * 2f) * 4f;
                    p.aLX = -12f;
                    p.aLZ = -34f;
                    p.bodyX = -5f;
                    p.headX = -8f;
                    p.headY *= 0.4f;
                    p.bob = Mathf.Abs(Mathf.Sin(time * 3f)) * 0.02f;
                    p.browUp = 0.6f;
                    p.smile = 1f;
                    break;
                case AnimMode.Carry:
                    p.aRX = -55f;
                    p.aRZ = -14f;
                    p.aLX = -50f;
                    p.aLZ = 16f;
                    p.headX = -2f;
                    p.browUp = 0.5f;
                    p.smile = 1f;
                    break;
                case AnimMode.Eat:
                {
                    float c = Mathf.Repeat(time * 0.4f, 1f);
                    p.aRX = c < 0.25f ? Mathf.Lerp(-10f, -115f, c / 0.25f) : c < 0.5f ? -115f : Mathf.Lerp(-115f, -10f, (c - 0.5f) / 0.5f);
                    p.aRZ = -10f;
                    p.mouthOpen = c > 0.2f && c < 0.55f ? Mathf.Abs(Mathf.Sin(time * 9f)) * 0.8f : 0f;
                    p.smile = 0.6f;
                    break;
                }
                case AnimMode.Hoe:
                {
                    float c = Mathf.Repeat(time * 0.8f, 1f);
                    float swing = c < 0.6f ? Mathf.SmoothStep(0f, 1f, c / 0.6f) : 1f - (c - 0.6f) / 0.4f;
                    p.aRX = Mathf.Lerp(-30f, -95f, swing);
                    p.aLX = Mathf.Lerp(-25f, -85f, swing);
                    p.aLZ = 14f;
                    p.aRZ = -6f;
                    p.bodyX = Mathf.Lerp(12f, 4f, swing);
                    p.lLX = -14f;
                    p.lRX = 10f;
                    p.headX = 12f;
                    p.headY = 0f;
                    p.smile = 0.8f;
                    break;
                }
                case AnimMode.Ride:
                {
                    float c = time * 8.5f * Mathf.Clamp(speedFactor, 0.35f, 1.8f);
                    p.bob = Mathf.Abs(Mathf.Sin(c)) * 0.045f;
                    p.bodyX = 6f + Mathf.Sin(c) * 2.5f;
                    p.headX = -4f;
                    p.headY = Mathf.Sin(time * 0.9f) * 8f;
                    // Straddle cleanly over the saddle sides so chibi boots never clip into the pony torso!
                    p.lLX = -58f;
                    p.lRX = -58f;
                    p.lLZ = -32f;
                    p.lRZ = 32f;
                    // Hold reins gently forward
                    p.aLX = -44f + Mathf.Sin(c) * 4f;
                    p.aRX = -44f + Mathf.Sin(c) * 4f;
                    p.aLZ = 12f;
                    p.aRZ = -12f;
                    p.smile = 0.9f;
                    break;
                }
            }
        }

        static float Ease(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));

        void UpdateReach(PoseFrame p, float dt)
        {
            Vector3 wanted = Vector3.zero;
            if (p.reach && workTarget != null && body != null && armR != null && handSocket != null && mode != AnimMode.Walk)
            {
                // Where would the shoulder be at the moment of contact? Pose the body as it is at contact and look.
                body.localRotation = bodyRest * Quaternion.Euler(p.contactLean, 0f, 0f);
                body.localPosition = bodyRestPos + new Vector3(0f, p.bob, 0f);
                armR.localRotation = armRRest;
                Vector3 shoulder = armR.position;
                float reach = (handSocket.TransformPoint(contactR) - shoulder).magnitude;
                float drop = shoulder.y - p.targetR.y;
                float ahead = Mathf.Sqrt(Mathf.Max(reach * reach - drop * drop, 0.0004f));
                Vector3 facing = transform.parent != null ? transform.parent.forward : transform.forward;
                facing.y = 0f;
                facing = facing.sqrMagnitude < 1e-4f ? Vector3.forward : facing.normalized;
                Vector3 desired = p.targetR - facing * ahead;
                Vector3 delta = desired - shoulder;
                delta.y = 0f;
                Vector3 parentDelta = transform.parent != null ? transform.parent.InverseTransformVector(delta) : delta;
                wanted = Vector3.ClampMagnitude(reachShift + parentDelta, maxReachStep);
            }
            reachShift = Vector3.MoveTowards(reachShift, wanted, 1.2f * dt);
            transform.localPosition = rootRestPos + seatOffset + reachShift;
        }

        void ApplyBody(PoseFrame p, float w)
        {
            if (body)
            {
                body.localRotation = Quaternion.Slerp(fromBody, bodyRest * Quaternion.Euler(p.bodyX, p.bodyY, p.bodyZ), w);
                body.localPosition = Vector3.Lerp(fromBodyPos, bodyRestPos + new Vector3(p.hipX, p.bob, 0f), w);
            }
            if (legL) legL.localRotation = Quaternion.Slerp(fromLegL, legLRest * Quaternion.Euler(p.lLX, 0f, p.lLZ), w);
            if (legR) legR.localRotation = Quaternion.Slerp(fromLegR, legRRest * Quaternion.Euler(p.lRX, 0f, p.lRZ), w);
        }

        void ComputeArms(ref PoseFrame p, float time)
        {
            p.armR = armRRest * Quaternion.Euler(p.aRX, 0f, p.aRZ);
            p.armL = armLRest * Quaternion.Euler(p.aLX, 0f, p.aLZ);
            if (p.solveR && armR != null && handSocket != null)
                p.armR = SolveArm(armR, armRRest, handSocket, contactR, p.targetR) * Quaternion.Euler(p.windR, 0f, p.rollR);
            if (p.solveL && armL != null)
            {
                var socket = handSocketL != null ? handSocketL : null;
                p.armL = socket != null
                    ? SolveArm(armL, armLRest, socket, contactL, p.targetL) * Quaternion.Euler(p.windL, 0f, 0f)
                    : armLRest * Quaternion.Euler(p.aLX, 0f, p.aLZ);
            }
            if (p.pulse)
            {
                // Where the contact actually is this frame (after the arm is posed).
                if (armR) armR.localRotation = p.armR;
                p.pulseAt = handSocket != null ? handSocket.TransformPoint(contactR) : transform.position;
            }
        }

        /// <summary>
        /// Rotation (in the arm's parent space) that points the arm so the contact point lands on target.
        /// A single-bone arm can only aim; UpdateReach makes the distance right.
        /// </summary>
        static Quaternion SolveArm(Transform arm, Quaternion rest, Transform socket, Vector3 contactInSocket, Vector3 target)
        {
            arm.localRotation = rest;
            Vector3 shoulder = arm.position;
            Vector3 v = socket.TransformPoint(contactInSocket) - shoulder;
            Vector3 d = target - shoulder;
            if (v.sqrMagnitude < 1e-6f || d.sqrMagnitude < 1e-6f) return rest;
            Quaternion worldAim = Quaternion.FromToRotation(v, d) * arm.rotation;
            Quaternion parentRot = arm.parent != null ? arm.parent.rotation : Quaternion.identity;
            return Quaternion.Inverse(parentRot) * worldAim;
        }

        void ApplyHead(PoseFrame p, float w, float dt, float time)
        {
            if (!head) return;
            Vector3? look = lookPoint;
            if (look == null && p.lookAtWork && workTarget != null) look = workTarget.position;
            float yaw = p.headY, pitch = p.headX;
            if (look.HasValue && body != null)
            {
                Vector3 dir = body.InverseTransformDirection(look.Value - head.position);
                float flat = new Vector2(dir.x, dir.z).magnitude;
                yaw = Mathf.Clamp(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, -60f, 60f);
                pitch = Mathf.Clamp(Mathf.Atan2(-dir.y, Mathf.Max(flat, 0.01f)) * Mathf.Rad2Deg, -25f, 35f);
            }
            float k = 1f - Mathf.Exp(-8f * dt);
            lookYaw = Mathf.Lerp(lookYaw, yaw, k);
            lookPitch = Mathf.Lerp(lookPitch, pitch, k);
            head.localRotation = Quaternion.Slerp(fromHead, headRest * Quaternion.Euler(lookPitch, lookYaw, p.headZ), w);
        }

        void ApplyFace(PoseFrame p, float dt, float time)
        {
            // Blink every few seconds (and a quick double blink now and then).
            blinkClock += dt;
            float eyeOpen = 1f;
            if (blinkClock > blinkTimer)
            {
                float b = (blinkClock - blinkTimer) / 0.14f;
                eyeOpen = b < 1f ? Mathf.Abs(b * 2f - 1f) : 1f;
                if (b >= 1f)
                {
                    blinkClock = 0f;
                    blinkTimer = UnityEngine.Random.value < 0.2f ? 0.25f : UnityEngine.Random.Range(2.2f, 5f);
                }
            }
            eyeOpen = Mathf.Max(0.12f, eyeOpen);
            if (eyeL) eyeL.localScale = new Vector3(eyeLScale.x, eyeLScale.y * eyeOpen, eyeLScale.z);
            if (eyeR) eyeR.localScale = new Vector3(eyeRScale.x, eyeRScale.y * eyeOpen, eyeRScale.z);

            float up = p.browUp * 0.018f;
            if (browL)
            {
                browL.localPosition = browLPos + new Vector3(0f, up + p.browWorry * 0.008f, 0f);
                browL.localRotation = browLRot * Quaternion.Euler(0f, 0f, -p.browWorry * 16f);
            }
            if (browR)
            {
                browR.localPosition = browRPos + new Vector3(0f, up + p.browWorry * 0.008f, 0f);
                browR.localRotation = browRRot * Quaternion.Euler(0f, 0f, p.browWorry * 16f);
            }
            if (mouth)
            {
                float open = 1f + p.mouthOpen * 1.4f;
                float wide = 1f + Mathf.Clamp(p.smile, -1f, 1f) * 0.18f;
                mouth.localScale = new Vector3(mouthScale.x * wide, mouthScale.y * open, mouthScale.z);
            }
        }

        void FollowProps()
        {
            if (propsR != null && handSocket != null) propsR.SetPositionAndRotation(handSocket.position, handSocket.rotation);
            if (propsL != null && handSocketL != null) propsL.SetPositionAndRotation(handSocketL.position, handSocketL.rotation);
        }

        void CheckAnimatorParameters()
        {
            animatorChecked = true;
            foreach (var param in animator.parameters)
            {
                if (param.name == "Speed" && param.type == AnimatorControllerParameterType.Float) hasSpeedParam = true;
                if (param.name == "Activity" && param.type == AnimatorControllerParameterType.Int) hasActivityParam = true;
            }
        }

        public static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
