using UnityEngine;

namespace TownPrototype
{
    public enum AnimMode { Idle, Walk, Hammer, Work, Sweep, Water, Read, Talk, Worried, Proud, Eat, Hoe }

    /// <summary>
    /// Procedural animation for the placeholder characters. It drives child transforms named
    /// Rig_Body, Rig_Head, Rig_ArmL, Rig_ArmR, Rig_LegL, Rig_LegR (found automatically).
    /// When you replace a Visual_* prefab with a real model, either keep those names or add an Animator:
    /// if an Animator is present this component only forwards "Speed" (float) and "Activity" (int) parameters.
    /// </summary>
    public class CharacterVisual : MonoBehaviour
    {
        public Transform body;
        public Transform head;
        public Transform armL;
        public Transform armR;
        public Transform legL;
        public Transform legR;
        [Tooltip("Held props are attached here. Optional.")]
        public Transform handSocket;
        public float walkCycleSpeed = 9f;
        [Tooltip("Random offset so residents don't move in lockstep.")]
        public float phaseOffset;

        AnimMode mode = AnimMode.Idle;
        float speedFactor = 1f;
        float t;
        Animator animator;
        Quaternion bodyRest, headRest, armLRest, armRRest, legLRest, legRRest;
        Vector3 bodyRestPos;
        bool cached;
        bool animatorChecked, hasSpeedParam, hasActivityParam;

        public AnimMode Mode => mode;
        public Transform HandSocket => handSocket;

        void Awake()
        {
            AutoAssign();
            animator = GetComponentInChildren<Animator>();
            CacheRest();
            if (phaseOffset == 0f) phaseOffset = Random.Range(0f, 10f);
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
            cached = true;
        }

        public void SetMode(AnimMode newMode, float speed = 1f)
        {
            mode = newMode;
            speedFactor = Mathf.Clamp(speed, 0.5f, 2.5f);
        }

        void Update()
        {
            if (!cached) CacheRest();
            t += Time.deltaTime;
            float time = t + phaseOffset;

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                if (!animatorChecked) CheckAnimatorParameters();
                if (hasSpeedParam) animator.SetFloat("Speed", mode == AnimMode.Walk ? speedFactor : 0f);
                if (hasActivityParam) animator.SetInteger("Activity", (int)mode);
                return;
            }

            float bodyX = 0f, bodyY = 0f, bodyZ = 0f, bob = Mathf.Sin(time * 2f) * 0.008f;
            float headX = 0f, headZ = Mathf.Sin(time * 0.7f) * 2f;
            float aLX = Mathf.Sin(time * 1.3f) * 3f, aLZ = 0f;
            float aRX = -Mathf.Sin(time * 1.3f) * 3f, aRZ = 0f;
            float lLX = 0f, lRX = 0f;

            switch (mode)
            {
                case AnimMode.Walk:
                {
                    float p = time * walkCycleSpeed * speedFactor;
                    float s = Mathf.Sin(p);
                    lLX = s * 28f; lRX = -s * 28f;
                    aLX = -s * 22f; aRX = s * 22f;
                    bob = Mathf.Abs(Mathf.Cos(p)) * 0.045f;
                    bodyZ = s * 3f;
                    headZ = -s * 2f;
                    break;
                }
                case AnimMode.Hammer:
                {
                    float p = Mathf.Repeat(time * 1.2f, 1f);
                    aRX = p < 0.7f ? Mathf.Lerp(-60f, -150f, Mathf.SmoothStep(0f, 1f, p / 0.7f))
                                   : Mathf.Lerp(-150f, -55f, (p - 0.7f) / 0.3f);
                    aLX = -50f;
                    bodyX = 6f;
                    headX = 12f;
                    break;
                }
                case AnimMode.Work:
                    aLX = -55f + Mathf.Sin(time * 6f) * 12f;
                    aRX = -55f - Mathf.Sin(time * 6f) * 12f;
                    bodyX = 9f;
                    headX = 14f;
                    break;
                case AnimMode.Sweep:
                    aLX = -35f; aRX = -35f;
                    aLZ = Mathf.Sin(time * 3f) * 18f;
                    aRZ = Mathf.Sin(time * 3f) * 18f;
                    bodyY = Mathf.Sin(time * 3f) * 10f;
                    bodyX = 5f;
                    break;
                case AnimMode.Water:
                    aRX = -70f + Mathf.Sin(time * 1.5f) * 6f;
                    aLX = -10f;
                    bodyX = 6f;
                    headX = 10f;
                    break;
                case AnimMode.Read:
                    aLX = -70f; aRX = -70f;
                    aLZ = 12f; aRZ = -12f;
                    headX = 16f + Mathf.Sin(time * 0.5f) * 2f;
                    break;
                case AnimMode.Talk:
                    headX = Mathf.Sin(time * 4f) * 5f;
                    aRX = -30f + Mathf.Sin(time * 2.5f) * 15f;
                    break;
                case AnimMode.Worried:
                    headX = 16f;
                    headZ = Mathf.Sin(time * 1.2f) * 6f;
                    aLZ = -8f; aRZ = 8f;
                    bodyX = 4f;
                    break;
                case AnimMode.Proud:
                    aRX = -100f + Mathf.Sin(time * 2f) * 4f;
                    bodyX = -4f;
                    headX = -6f;
                    bob = Mathf.Abs(Mathf.Sin(time * 3f)) * 0.02f;
                    break;
                case AnimMode.Eat:
                {
                    float p = Mathf.Repeat(time * 0.4f, 1f);
                    aRX = p < 0.25f ? Mathf.Lerp(-10f, -115f, p / 0.25f) : p < 0.5f ? -115f : Mathf.Lerp(-115f, -10f, (p - 0.5f) / 0.5f);
                    break;
                }
                case AnimMode.Hoe:
                {
                    float p = Mathf.Repeat(time * 0.8f, 1f);
                    float swing = p < 0.6f ? Mathf.SmoothStep(0f, 1f, p / 0.6f) : 1f - (p - 0.6f) / 0.4f;
                    aRX = Mathf.Lerp(-30f, -90f, swing);
                    aLX = Mathf.Lerp(-25f, -80f, swing);
                    bodyX = 8f;
                    headX = 10f;
                    break;
                }
            }

            if (body)
            {
                body.localRotation = bodyRest * Quaternion.Euler(bodyX, bodyY, bodyZ);
                body.localPosition = bodyRestPos + new Vector3(0f, bob, 0f);
            }
            if (head) head.localRotation = headRest * Quaternion.Euler(headX, 0f, headZ);
            if (armL) armL.localRotation = armLRest * Quaternion.Euler(aLX, 0f, aLZ);
            if (armR) armR.localRotation = armRRest * Quaternion.Euler(aRX, 0f, aRZ);
            if (legL) legL.localRotation = legLRest * Quaternion.Euler(lLX, 0f, 0f);
            if (legR) legR.localRotation = legRRest * Quaternion.Euler(lRX, 0f, 0f);
        }

        void CheckAnimatorParameters()
        {
            animatorChecked = true;
            foreach (var p in animator.parameters)
            {
                if (p.name == "Speed" && p.type == AnimatorControllerParameterType.Float) hasSpeedParam = true;
                if (p.name == "Activity" && p.type == AnimatorControllerParameterType.Int) hasActivityParam = true;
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
