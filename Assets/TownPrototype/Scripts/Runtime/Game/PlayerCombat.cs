using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Cozy third-person melee attack (LMB) and dodge dash (Space) for fighting wild monsters outside town.
    /// Shows a procedural wooden/iron sword and slash arc on swing, drains stamina, and regenerates stamina smoothly.
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        public float attackRange = 2.65f;
        public float attackCooldown = 0.42f;
        public float attackStaminaCost = 12f;
        public float dodgeStaminaCost = 18f;
        public float dodgeDuration = 0.26f;
        public float dodgeSpeed = 10.5f;
        public float staminaRegenPerSecond = 22f;

        public bool IsInvulnerable => dodgeTimer > 0f;
        public bool IsDodging => dodgeTimer > 0f;

        float cooldownTimer;
        float swingVisualTimer;
        float dodgeTimer;
        Vector3 dodgeDir;
        CharacterController controller;
        GameObject slashVisual;
        Renderer bladeRenderer;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            BuildSlashVisual();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsReady || gm.IsPausedOrMenu) return;
            var w = gm.Session?.World;
            if (w == null) return;

            float dt = Time.deltaTime;
            if (cooldownTimer > 0f) cooldownTimer -= dt;
            if (swingVisualTimer > 0f)
            {
                swingVisualTimer -= dt;
                if (slashVisual != null)
                {
                    slashVisual.SetActive(swingVisualTimer > 0f);
                    float progress = 1f - Mathf.Clamp01(swingVisualTimer / 0.22f);
                    slashVisual.transform.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-65f, 75f, progress), 0f);
                }
            }

            if (dodgeTimer > 0f)
            {
                dodgeTimer -= dt;
                if (controller != null && controller.enabled)
                    controller.Move(dodgeDir * (dodgeSpeed * dt));
            }
            else if (w.playerStamina < w.playerMaxStamina)
            {
                w.playerStamina = Mathf.Min(w.playerMaxStamina, w.playerStamina + staminaRegenPerSecond * dt);
            }

            bool blocked = gm.IsBusy || (gm.Dialogue != null && (gm.Dialogue.IsOpen || Time.frameCount == gm.Dialogue.ClosedFrame)) || gm.AnyGameplayOverlayOpen;
            if (blocked) return;

            bool mounted = MountController.Instance != null && MountController.Instance.IsMounted;
            if (!mounted && InputReader.DodgePressed() && dodgeTimer <= 0f && w.playerStamina >= dodgeStaminaCost)
            {
                w.playerStamina -= dodgeStaminaCost;
                dodgeTimer = dodgeDuration;
                dodgeDir = transform.forward;
                dodgeDir.y = 0f;
                if (dodgeDir.sqrMagnitude < 0.01f) dodgeDir = Vector3.forward;
                dodgeDir.Normalize();
            }

            // Left-click attacks when cursor is locked (in-world combat), or when near a wild monster (never when clicking UI).
            bool pointerOverUi = UnityEngine.EventSystems.EventSystem.current != null &&
                                 UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
            bool canAttackClick = Cursor.lockState == CursorLockMode.Locked || (!pointerOverUi && HasNearbyMonster(4.5f));
            if (!mounted && canAttackClick && InputReader.AttackPressed() && cooldownTimer <= 0f && w.playerStamina >= attackStaminaCost)
            {
                PerformAttack(w);
            }
        }

        bool HasNearbyMonster(float range)
        {
            foreach (var m in WildMonster.All)
                if (m != null && m.IsAlive && Vector3.Distance(transform.position, m.transform.position) <= range)
                    return true;
            return false;
        }

        void PerformAttack(WorldState w)
        {
            w.playerStamina -= attackStaminaCost;
            cooldownTimer = attackCooldown;
            swingVisualTimer = 0.22f;
            if (bladeRenderer != null)
            {
                bool iron = w.equippedWeaponId == "iron_sword" || w.HasItem("iron_sword");
                bladeRenderer.sharedMaterial.color = iron ? new Color(0.80f, 0.85f, 0.92f) : new Color(0.76f, 0.56f, 0.34f);
            }
            if (slashVisual != null) slashVisual.SetActive(true);
            TownAudioManager.PlayAttackSwing();

            int dmg = TownEconomy.GetWeaponDamage(w);
            bool hitAny = false;
            foreach (var m in WildMonster.All)
            {
                if (m == null || !m.IsAlive) continue;
                Vector3 to = m.transform.position - transform.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d > attackRange) continue;
                if (d > 0.4f && Vector3.Dot(transform.forward, to.normalized) < -0.15f) continue;
                m.TakeDamage(dmg, transform.position);
                hitAny = true;
            }
            if (hitAny) TownAudioManager.PlayHit();
        }

        void BuildSlashVisual()
        {
            slashVisual = new GameObject("SwordSwingPivot");
            slashVisual.transform.SetParent(transform, false);
            slashVisual.transform.localPosition = new Vector3(0f, 0.85f, 0.2f);

            var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blade.name = "SwordBlade";
            Destroy(blade.GetComponent<Collider>());
            blade.transform.SetParent(slashVisual.transform, false);
            blade.transform.localPosition = new Vector3(0f, 0f, 0.72f);
            blade.transform.localScale = new Vector3(0.09f, 0.05f, 1.15f);
            var shader = Shader.Find("TownPrototype/ChibiToon")
                         ?? Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("UI/Default")
                         ?? Shader.Find("Standard");
            bladeRenderer = blade.GetComponent<MeshRenderer>();
            if (shader != null)
            {
                var mat = new Material(shader) { color = new Color(0.78f, 0.60f, 0.38f) };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.78f, 0.60f, 0.38f));
                bladeRenderer.sharedMaterial = mat;
            }

            slashVisual.SetActive(false);
        }
    }
}
