using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Cozy low-poly Q-style pony mount. Press M to summon & mount/dismount anywhere, or press E beside the pony.
    /// While mounted, follows the player's CharacterController smoothly with animated galloping legs and boosted speed.
    /// </summary>
    public class MountController : MonoBehaviour
    {
        public static MountController Instance { get; private set; }

        public float mountedWalkSpeed = 7.4f;
        public float mountedGallopSpeed = 11.5f;
        public float riderSeatHeight = 0.56f;
        public float riderSeatBackOffset = -0.06f;

        public bool IsMounted { get; private set; }

        Transform legFL, legFR, legBL, legBR, headPivot, tailPivot, bodyRoot;
        Interactable interactable;
        float gaitPhase;
        Vector3 lastPos;

        void Awake()
        {
            Instance = this;
            EnsureVisual();
            interactable = GetComponent<Interactable>() ?? gameObject.AddComponent<Interactable>();
            interactable.kind = InteractionKind.Mount;
            interactable.radius = 2.6f;
            lastPos = transform.position;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static MountController EnsureInScene(Vector3 defaultSpawn)
        {
            var existing = FindAnyObjectByType<MountController>();
            if (existing != null) return existing;
            var go = new GameObject("PlayerMount_Pony");
            go.transform.position = defaultSpawn;
            return go.AddComponent<MountController>();
        }

        public void ToggleMount(PlayerController player)
        {
            if (player == null) return;
            if (IsMounted) Dismount(player);
            else Mount(player);
        }

        public void Mount(PlayerController player)
        {
            if (player == null || IsMounted) return;
            if (GameManager.Instance != null && GameManager.Instance.IsIndoors)
            {
                GameManager.Instance.ShowToast(GameLocalization.T("Too cozy indoors! Step outside to summon your pony.", "室内空间太小，走出房间再召唤小马吧！"));
                return;
            }
            IsMounted = true;
            if (interactable != null) interactable.enabled = false;
            transform.SetPositionAndRotation(player.transform.position, player.transform.rotation);
            player.SetMounted(true, this);
            TownAudioManager.PlayMount(true);
            if (GameManager.Instance != null)
                GameManager.Instance.ShowToast(GameLocalization.T("Mounted pony! Shift to gallop, M to dismount.", "已骑上小马！按住 Shift 疾驰，按 M 下马。"));
        }

        public void Dismount(PlayerController player)
        {
            if (!IsMounted) return;
            IsMounted = false;
            if (player != null)
            {
                player.SetMounted(false, null);
                // Park pony slightly to the right so player steps off cleanly
                transform.position = player.transform.position + player.transform.right * 1.15f;
                transform.rotation = player.transform.rotation;
            }
            if (interactable != null) interactable.enabled = true;
            ResetLimbs();
            TownAudioManager.PlayMount(false);
            if (GameManager.Instance != null)
                GameManager.Instance.ShowToast(GameLocalization.T("Dismounted.", "已下马。"));
        }

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            if (IsMounted && gm != null && gm.Player != null)
            {
                transform.SetPositionAndRotation(gm.Player.transform.position, gm.Player.transform.rotation);
            }

            float dt = Time.deltaTime;
            float speed = dt > 0.0001f ? Vector3.Distance(transform.position, lastPos) / dt : 0f;
            lastPos = transform.position;
            AnimateGait(speed, dt);
        }

        void AnimateGait(float speed, float dt)
        {
            if (legFL == null) return;
            if (speed > 0.25f)
            {
                float freq = Mathf.Lerp(7f, 14f, Mathf.Clamp01(speed / mountedGallopSpeed));
                gaitPhase += dt * freq;
                float swing = Mathf.Lerp(20f, 44f, Mathf.Clamp01(speed / mountedGallopSpeed));
                float a = Mathf.Sin(gaitPhase) * swing;
                float b = Mathf.Sin(gaitPhase + Mathf.PI * 0.85f) * swing;
                legFL.localRotation = Quaternion.Euler(a, 0f, 0f);
                legFR.localRotation = Quaternion.Euler(b, 0f, 0f);
                legBL.localRotation = Quaternion.Euler(-b, 0f, 0f);
                legBR.localRotation = Quaternion.Euler(-a, 0f, 0f);
                if (bodyRoot != null)
                    bodyRoot.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(gaitPhase)) * 0.06f, 0f);
                if (headPivot != null)
                    headPivot.localRotation = Quaternion.Euler(10f + Mathf.Sin(gaitPhase) * 6f, 0f, 0f);
                if (tailPivot != null)
                    tailPivot.localRotation = Quaternion.Euler(-25f + Mathf.Cos(gaitPhase) * 10f, 0f, 0f);
            }
            else
            {
                gaitPhase += dt * 1.8f;
                ResetLimbs();
                if (headPivot != null)
                    headPivot.localRotation = Quaternion.Euler(Mathf.Sin(gaitPhase) * 4f, Mathf.Sin(gaitPhase * 0.6f) * 6f, 0f);
                if (tailPivot != null)
                    tailPivot.localRotation = Quaternion.Euler(-12f, Mathf.Sin(gaitPhase * 1.5f) * 10f, 0f);
            }
        }

        void ResetLimbs()
        {
            if (legFL != null) legFL.localRotation = Quaternion.identity;
            if (legFR != null) legFR.localRotation = Quaternion.identity;
            if (legBL != null) legBL.localRotation = Quaternion.identity;
            if (legBR != null) legBR.localRotation = Quaternion.identity;
            if (bodyRoot != null) bodyRoot.localPosition = Vector3.zero;
        }

        void EnsureVisual()
        {
            if (transform.Find("PonyBody") != null)
            {
                bodyRoot = transform.Find("PonyBody");
                legFL = bodyRoot.Find("LegFL");
                legFR = bodyRoot.Find("LegFR");
                legBL = bodyRoot.Find("LegBL");
                legBR = bodyRoot.Find("LegBR");
                headPivot = bodyRoot.Find("HeadPivot");
                tailPivot = bodyRoot.Find("TailPivot");
                return;
            }

            var coat = MakeMat(new Color(0.96f, 0.75f, 0.48f), 0.24f);
            var mane = MakeMat(new Color(1.00f, 0.94f, 0.78f), 0.26f);
            var saddle = MakeMat(new Color(0.94f, 0.36f, 0.32f), 0.28f);
            var gold = MakeMat(new Color(1.00f, 0.84f, 0.32f), 0.55f);
            var cream = MakeMat(new Color(1.00f, 0.96f, 0.88f), 0.20f);
            var blush = MakeMat(new Color(1.00f, 0.58f, 0.68f), 0.20f);
            var dark = MakeMat(new Color(0.16f, 0.11f, 0.14f), 0.85f);
            var shine = MakeMat(Color.white, 0.95f);

            bodyRoot = new GameObject("PonyBody").transform;
            bodyRoot.SetParent(transform, false);

            // Plump, rounded Q-chibi honey-cream pony torso + wide cozy coral saddle + stirrups & reins!
            Part(bodyRoot, "Torso", PrimitiveType.Sphere, coat, new Vector3(0f, 0.68f, 0f), new Vector3(0.72f, 0.54f, 1.14f));
            Part(bodyRoot, "Belly", PrimitiveType.Sphere, cream, new Vector3(0f, 0.58f, 0.02f), new Vector3(0.58f, 0.36f, 0.92f));
            Part(bodyRoot, "Saddle", PrimitiveType.Sphere, saddle, new Vector3(0f, 0.88f, -0.04f), new Vector3(0.68f, 0.18f, 0.58f));
            Part(bodyRoot, "SaddleGoldTrim", PrimitiveType.Cube, gold, new Vector3(0f, 0.94f, -0.24f), new Vector3(0.48f, 0.08f, 0.08f));
            Part(bodyRoot, "StirrupL", PrimitiveType.Cube, gold, new Vector3(-0.34f, 0.72f, -0.02f), new Vector3(0.04f, 0.24f, 0.06f));
            Part(bodyRoot, "StirrupR", PrimitiveType.Cube, gold, new Vector3(0.34f, 0.72f, -0.02f), new Vector3(0.04f, 0.24f, 0.06f));
            Part(bodyRoot, "ReinL", PrimitiveType.Cube, saddle, new Vector3(-0.18f, 1.00f, 0.26f), new Vector3(0.03f, 0.03f, 0.52f), new Vector3(-16f, 6f, 0f));
            Part(bodyRoot, "ReinR", PrimitiveType.Cube, saddle, new Vector3(0.18f, 1.00f, 0.26f), new Vector3(0.03f, 0.03f, 0.52f), new Vector3(-16f, -6f, 0f));

            // Cute big chibi pony head, sparkling eyes, pink blush & fluffy mane!
            headPivot = new GameObject("HeadPivot").transform;
            headPivot.SetParent(bodyRoot, false);
            headPivot.localPosition = new Vector3(0f, 0.84f, 0.44f);
            Part(headPivot, "Neck", PrimitiveType.Capsule, coat, new Vector3(0f, 0.14f, 0.06f), new Vector3(0.32f, 0.24f, 0.32f), new Vector3(22f, 0f, 0f));
            Part(headPivot, "Head", PrimitiveType.Sphere, coat, new Vector3(0f, 0.36f, 0.24f), new Vector3(0.44f, 0.38f, 0.50f));
            Part(headPivot, "Snout", PrimitiveType.Sphere, cream, new Vector3(0f, 0.28f, 0.46f), new Vector3(0.30f, 0.24f, 0.22f));
            Part(headPivot, "ManeTop", PrimitiveType.Sphere, mane, new Vector3(0f, 0.53f, 0.22f), new Vector3(0.24f, 0.16f, 0.26f));
            Part(headPivot, "ManeBack", PrimitiveType.Sphere, mane, new Vector3(0f, 0.34f, 0.02f), new Vector3(0.22f, 0.38f, 0.24f), new Vector3(18f, 0f, 0f));
            Part(headPivot, "EarL", PrimitiveType.Sphere, coat, new Vector3(-0.15f, 0.56f, 0.16f), new Vector3(0.11f, 0.20f, 0.09f), new Vector3(0f, 0f, 16f));
            Part(headPivot, "EarR", PrimitiveType.Sphere, coat, new Vector3(0.15f, 0.56f, 0.16f), new Vector3(0.11f, 0.20f, 0.09f), new Vector3(0f, 0f, -16f));
            Part(headPivot, "EyeL", PrimitiveType.Sphere, dark, new Vector3(-0.19f, 0.39f, 0.34f), new Vector3(0.085f, 0.105f, 0.065f));
            Part(headPivot, "EyeR", PrimitiveType.Sphere, dark, new Vector3(0.19f, 0.39f, 0.34f), new Vector3(0.085f, 0.105f, 0.065f));
            Part(headPivot, "EyeShineL", PrimitiveType.Sphere, shine, new Vector3(-0.21f, 0.42f, 0.37f), Vector3.one * 0.032f);
            Part(headPivot, "EyeShineR", PrimitiveType.Sphere, shine, new Vector3(0.21f, 0.42f, 0.37f), Vector3.one * 0.032f);
            Part(headPivot, "BlushL", PrimitiveType.Sphere, blush, new Vector3(-0.19f, 0.31f, 0.38f), new Vector3(0.08f, 0.048f, 0.04f));
            Part(headPivot, "BlushR", PrimitiveType.Sphere, blush, new Vector3(0.19f, 0.31f, 0.38f), new Vector3(0.08f, 0.048f, 0.04f));

            // Fluffy rounded pony tail
            tailPivot = new GameObject("TailPivot").transform;
            tailPivot.SetParent(bodyRoot, false);
            tailPivot.localPosition = new Vector3(0f, 0.72f, -0.52f);
            Part(tailPivot, "TailPuff", PrimitiveType.Sphere, mane, new Vector3(0f, -0.14f, -0.08f), new Vector3(0.22f, 0.38f, 0.22f), new Vector3(-24f, 0f, 0f));

            // 4 cute rounded pony legs
            legFL = MakeLeg(bodyRoot, "LegFL", new Vector3(-0.19f, 0.48f, 0.32f), coat, cream, dark);
            legFR = MakeLeg(bodyRoot, "LegFR", new Vector3(0.19f, 0.48f, 0.32f), coat, cream, dark);
            legBL = MakeLeg(bodyRoot, "LegBL", new Vector3(-0.19f, 0.48f, -0.32f), coat, cream, dark);
            legBR = MakeLeg(bodyRoot, "LegBR", new Vector3(0.19f, 0.48f, -0.32f), coat, cream, dark);
        }

        static Transform MakeLeg(Transform parent, string name, Vector3 pivotPos, Material coat, Material sock, Material hoof)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = pivotPos;
            Part(pivot, "Upper", PrimitiveType.Capsule, coat, new Vector3(0f, -0.18f, 0f), new Vector3(0.15f, 0.22f, 0.15f));
            Part(pivot, "Sock", PrimitiveType.Sphere, sock, new Vector3(0f, -0.35f, 0f), new Vector3(0.16f, 0.14f, 0.16f));
            Part(pivot, "Hoof", PrimitiveType.Sphere, hoof, new Vector3(0f, -0.43f, 0.01f), new Vector3(0.16f, 0.10f, 0.18f));
            return pivot;
        }

        static void Part(Transform parent, string name, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static Material MakeMat(Color color, float smoothness = 0.24f)
        {
            var shader = Shader.Find("TownPrototype/ChibiToon")
                         ?? Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("UI/Default")
                         ?? Shader.Find("Standard");
            if (shader == null) return null;
            var m = new Material(shader) { color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }
    }
}
