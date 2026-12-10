using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    public enum MonsterArchetype { ForestSlime, WildBoar, StoneGolem }

    /// <summary>
    /// Cozy Q-style outdoor wild monster with patrol, chase, lunge attack, hit feedback, drops and respawn.
    /// Stays inside its outdoor territory and never chases the player into the safe town street.
    /// </summary>
    public class WildMonster : MonoBehaviour
    {
        public static readonly List<WildMonster> All = new List<WildMonster>();

        public MonsterArchetype archetype = MonsterArchetype.ForestSlime;
        public int maxHp = 40;
        public int attackDamage = 8;
        public int rewardCoins = 6;
        public string dropItemId = "slime_gel";
        public int dropCount = 1;
        public float moveSpeed = 2.6f;
        public float patrolRadius = 5f;
        public float aggroRadius = 8.5f;
        public float attackRange = 1.65f;
        public float attackCooldown = 1.6f;
        public float respawnSeconds = 40f;

        public bool IsAlive => !dead;
        public int CurrentHp => hp;

        Vector3 homePosition;
        Vector3 patrolTarget;
        int hp;
        bool dead;
        float respawnTimer;
        float attackTimer;
        float hitFlashTimer;
        float hopPhase;
        float patrolWait;
        Vector3 knockbackVel;

        Transform bodyPivot;
        Transform hpBarRoot;
        Transform hpBarFill;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Awake()
        {
            homePosition = transform.position;
            ApplyArchetypeStats();
            hp = maxHp;
            EnsureVisual();
            PickNextPatrol();
        }

        void ApplyArchetypeStats()
        {
            switch (archetype)
            {
                case MonsterArchetype.ForestSlime:
                    maxHp = 40; attackDamage = 8; rewardCoins = 6; dropItemId = "slime_gel"; dropCount = 1; moveSpeed = 2.5f;
                    break;
                case MonsterArchetype.WildBoar:
                    maxHp = 75; attackDamage = 14; rewardCoins = 12; dropItemId = "boar_hide"; dropCount = 1; moveSpeed = 3.6f;
                    break;
                case MonsterArchetype.StoneGolem:
                    maxHp = 115; attackDamage = 20; rewardCoins = 22; dropItemId = "stone_core"; dropCount = 1; moveSpeed = 2.1f;
                    break;
            }
        }

        public string DisplayName()
        {
            switch (archetype)
            {
                case MonsterArchetype.ForestSlime: return GameLocalization.T("Forest Slime", "林地史莱姆");
                case MonsterArchetype.WildBoar: return GameLocalization.T("Wild Boar", "森林野猪");
                case MonsterArchetype.StoneGolem: return GameLocalization.T("Ancient Stone Golem", "古石傀儡");
                default: return archetype.ToString();
            }
        }

        public void ResetDaily()
        {
            dead = false;
            hp = maxHp;
            respawnTimer = 0f;
            transform.position = homePosition;
            if (bodyPivot != null) bodyPivot.gameObject.SetActive(true);
            UpdateHpBar();
        }

        public void TakeDamage(int amount, Vector3 hitFrom)
        {
            if (dead) return;
            hp = Mathf.Max(0, hp - Mathf.Max(1, amount));
            hitFlashTimer = 0.22f;
            Vector3 push = transform.position - hitFrom;
            push.y = 0f;
            if (push.sqrMagnitude > 0.001f) knockbackVel = push.normalized * 5.2f;
            UpdateHpBar();

            if (hp <= 0) Die();
        }

        void Die()
        {
            dead = true;
            respawnTimer = respawnSeconds;
            if (bodyPivot != null) bodyPivot.gameObject.SetActive(false);
            if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);

            var gm = GameManager.Instance;
            var w = gm?.Session?.World;
            if (w != null)
            {
                w.AddItem(dropItemId, dropCount);
                w.coins += rewardCoins;
                if (archetype == MonsterArchetype.StoneGolem) w.AddItem("iron_ore", 1);
                w.Log($"Defeated {archetype}: +{dropItemId} x{dropCount}, +{rewardCoins} coins.");
                gm.Session.RaiseChanged();
                gm.ShowToast(GameLocalization.IsChinese
                    ? $"击败了{DisplayName()}！获得 {TownDatabase.ItemName(dropItemId)} ×{dropCount}，+{rewardCoins} 金币"
                    : $"Defeated {DisplayName()}! Got {TownDatabase.ItemName(dropItemId)} x{dropCount}, +{rewardCoins} coins");
            }
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsReady || gm.IsPausedOrMenu) return;

            float dt = Time.deltaTime;
            if (dead)
            {
                respawnTimer -= dt;
                if (respawnTimer <= 0f) ResetDaily();
                return;
            }

            if (attackTimer > 0f) attackTimer -= dt;
            if (hitFlashTimer > 0f) hitFlashTimer -= dt;

            if (knockbackVel.sqrMagnitude > 0.01f)
            {
                transform.position += knockbackVel * dt;
                knockbackVel = Vector3.Lerp(knockbackVel, Vector3.zero, 1f - Mathf.Exp(-10f * dt));
            }

            Vector3 playerPos = gm.Player != null ? gm.Player.transform.position : Vector3.zero;
            bool playerInWilds = playerPos.x < -31.5f || playerPos.x > 34.5f;
            float distPlayer = Vector3.Distance(transform.position, playerPos);
            float distHome = Vector3.Distance(transform.position, homePosition);

            bool chasing = gm.Player != null && playerInWilds && distPlayer <= aggroRadius && distHome <= patrolRadius * 2.4f;

            if (chasing)
            {
                Vector3 toPlayer = playerPos - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer), 1f - Mathf.Exp(-8f * dt));

                if (distPlayer <= attackRange)
                {
                    if (attackTimer <= 0f)
                    {
                        attackTimer = attackCooldown;
                        gm.DamagePlayer(attackDamage, DisplayName());
                    }
                }
                else
                {
                    MoveTowards(playerPos, moveSpeed, dt);
                }
            }
            else
            {
                if (distHome > patrolRadius * 1.3f)
                    MoveTowards(homePosition, moveSpeed * 0.85f, dt);
                else if (patrolWait > 0f)
                    patrolWait -= dt;
                else
                {
                    if (Vector3.Distance(transform.position, patrolTarget) < 0.6f)
                    {
                        patrolWait = 1.5f + Random.value * 2f;
                        PickNextPatrol();
                    }
                    else MoveTowards(patrolTarget, moveSpeed * 0.55f, dt);
                }
            }

            AnimateBody(dt, chasing);
            OrientHpBar();
        }

        void MoveTowards(Vector3 target, float speed, float dt)
        {
            Vector3 d = target - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            Vector3 next = transform.position + d.normalized * (speed * dt);
            // Keep monsters out of town street (-31.5..34.5)
            if (homePosition.x < -31.5f && next.x > -32.2f) next.x = -32.2f;
            if (homePosition.x > 34.5f && next.x < 35.5f) next.x = 35.5f;
            next.y = homePosition.y;
            transform.position = next;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-7f * dt));
        }

        void PickNextPatrol()
        {
            Vector2 r = Random.insideUnitCircle * patrolRadius;
            patrolTarget = homePosition + new Vector3(r.x, 0f, r.y);
            if (homePosition.x < -31.5f) patrolTarget.x = Mathf.Min(patrolTarget.x, -33f);
            if (homePosition.x > 34.5f) patrolTarget.x = Mathf.Max(patrolTarget.x, 36.5f);
        }

        void AnimateBody(float dt, bool active)
        {
            if (bodyPivot == null) return;
            hopPhase += dt * (active ? 8.5f : 3.5f);
            float hop = archetype == MonsterArchetype.ForestSlime ? Mathf.Abs(Mathf.Sin(hopPhase)) * 0.28f : Mathf.Abs(Mathf.Sin(hopPhase)) * 0.08f;
            bodyPivot.localPosition = new Vector3(0f, hop, 0f);
            float squash = hitFlashTimer > 0f ? 1.22f : 1f + Mathf.Sin(hopPhase * 2f) * (archetype == MonsterArchetype.ForestSlime ? 0.08f : 0.02f);
            bodyPivot.localScale = new Vector3(squash, 1f / Mathf.Sqrt(squash), squash);
        }

        void UpdateHpBar()
        {
            if (hpBarRoot == null || hpBarFill == null) return;
            bool show = !dead && hp < maxHp;
            hpBarRoot.gameObject.SetActive(show);
            float pct = maxHp > 0 ? Mathf.Clamp01((float)hp / maxHp) : 0f;
            hpBarFill.localScale = new Vector3(Mathf.Max(0.001f, pct), 1f, 1f);
            hpBarFill.localPosition = new Vector3((pct - 1f) * 0.5f, 0f, -0.01f);
        }

        void OrientHpBar()
        {
            if (hpBarRoot != null && hpBarRoot.gameObject.activeSelf && Camera.main != null)
                hpBarRoot.rotation = Camera.main.transform.rotation;
        }

        void EnsureVisual()
        {
            if (transform.Find("BodyPivot") != null)
            {
                bodyPivot = transform.Find("BodyPivot");
                hpBarRoot = transform.Find("HpBar");
                if (hpBarRoot != null) hpBarFill = hpBarRoot.Find("Fill");
                return;
            }

            bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(transform, false);
            var dark = MakeMat(new Color(0.14f, 0.10f, 0.16f), 0.85f);
            var cream = MakeMat(new Color(1.00f, 0.96f, 0.88f), 0.24f);
            var shine = MakeMat(Color.white, 0.95f);
            var blush = MakeMat(new Color(1.00f, 0.56f, 0.68f), 0.25f);

            if (archetype == MonsterArchetype.ForestSlime)
            {
                // Super cute glossy jelly mint-aqua chibi slime with bouncing leaf sprout & rosy cheeks!
                var jelly = MakeMat(new Color(0.32f, 0.90f, 0.68f), 0.78f);
                var sprout = MakeMat(new Color(0.46f, 0.88f, 0.30f), 0.30f);
                Part(bodyPivot, "Dome", PrimitiveType.Sphere, jelly, new Vector3(0f, 0.38f, 0f), new Vector3(0.92f, 0.74f, 0.92f));
                Part(bodyPivot, "TopDroplet", PrimitiveType.Sphere, jelly, new Vector3(0f, 0.72f, 0f), new Vector3(0.36f, 0.22f, 0.36f));
                Part(bodyPivot, "LeafA", PrimitiveType.Sphere, sprout, new Vector3(-0.08f, 0.85f, 0f), new Vector3(0.18f, 0.06f, 0.10f), new Vector3(0f, 0f, 25f));
                Part(bodyPivot, "LeafB", PrimitiveType.Sphere, sprout, new Vector3(0.08f, 0.85f, 0f), new Vector3(0.18f, 0.06f, 0.10f), new Vector3(0f, 0f, -25f));
                Part(bodyPivot, "EyeL", PrimitiveType.Sphere, dark, new Vector3(-0.17f, 0.43f, 0.41f), new Vector3(0.10f, 0.13f, 0.07f));
                Part(bodyPivot, "EyeR", PrimitiveType.Sphere, dark, new Vector3(0.17f, 0.43f, 0.41f), new Vector3(0.10f, 0.13f, 0.07f));
                Part(bodyPivot, "EyeShineL", PrimitiveType.Sphere, shine, new Vector3(-0.19f, 0.46f, 0.45f), Vector3.one * 0.036f);
                Part(bodyPivot, "EyeShineR", PrimitiveType.Sphere, shine, new Vector3(0.19f, 0.46f, 0.45f), Vector3.one * 0.036f);
                Part(bodyPivot, "BlushL", PrimitiveType.Sphere, blush, new Vector3(-0.26f, 0.35f, 0.37f), new Vector3(0.11f, 0.06f, 0.05f));
                Part(bodyPivot, "BlushR", PrimitiveType.Sphere, blush, new Vector3(0.26f, 0.35f, 0.37f), new Vector3(0.11f, 0.06f, 0.05f));
            }
            else if (archetype == MonsterArchetype.WildBoar)
            {
                // Round plump caramel chibi piggy boar with cute ears, rosy cheeks & cream tusks
                var fur = MakeMat(new Color(0.76f, 0.46f, 0.30f), 0.22f);
                var snout = MakeMat(new Color(1.00f, 0.74f, 0.72f), 0.30f);
                Part(bodyPivot, "Torso", PrimitiveType.Sphere, fur, new Vector3(0f, 0.48f, 0f), new Vector3(0.82f, 0.66f, 1.06f));
                Part(bodyPivot, "Head", PrimitiveType.Sphere, fur, new Vector3(0f, 0.56f, 0.48f), new Vector3(0.58f, 0.52f, 0.50f));
                Part(bodyPivot, "EarL", PrimitiveType.Sphere, fur, new Vector3(-0.24f, 0.80f, 0.44f), new Vector3(0.16f, 0.22f, 0.10f), new Vector3(0f, 0f, 22f));
                Part(bodyPivot, "EarR", PrimitiveType.Sphere, fur, new Vector3(0.24f, 0.80f, 0.44f), new Vector3(0.16f, 0.22f, 0.10f), new Vector3(0f, 0f, -22f));
                Part(bodyPivot, "Snout", PrimitiveType.Sphere, snout, new Vector3(0f, 0.48f, 0.74f), new Vector3(0.32f, 0.22f, 0.18f));
                Part(bodyPivot, "TuskL", PrimitiveType.Capsule, cream, new Vector3(-0.18f, 0.48f, 0.74f), new Vector3(0.07f, 0.13f, 0.07f), new Vector3(24f, 0f, 18f));
                Part(bodyPivot, "TuskR", PrimitiveType.Capsule, cream, new Vector3(0.18f, 0.48f, 0.74f), new Vector3(0.07f, 0.13f, 0.07f), new Vector3(24f, 0f, -18f));
                Part(bodyPivot, "EyeL", PrimitiveType.Sphere, dark, new Vector3(-0.18f, 0.62f, 0.68f), new Vector3(0.09f, 0.11f, 0.06f));
                Part(bodyPivot, "EyeR", PrimitiveType.Sphere, dark, new Vector3(0.18f, 0.62f, 0.68f), new Vector3(0.09f, 0.11f, 0.06f));
                Part(bodyPivot, "EyeShineL", PrimitiveType.Sphere, shine, new Vector3(-0.20f, 0.65f, 0.71f), Vector3.one * 0.032f);
                Part(bodyPivot, "EyeShineR", PrimitiveType.Sphere, shine, new Vector3(0.20f, 0.65f, 0.71f), Vector3.one * 0.032f);
                Part(bodyPivot, "BlushL", PrimitiveType.Sphere, blush, new Vector3(-0.26f, 0.54f, 0.64f), new Vector3(0.10f, 0.055f, 0.05f));
                Part(bodyPivot, "BlushR", PrimitiveType.Sphere, blush, new Vector3(0.26f, 0.54f, 0.64f), new Vector3(0.10f, 0.055f, 0.05f));
            }
            else
            {
                // Cute mossy cream-stone chibi crystal golem with glowing turquoise eyes & core
                var stone = MakeMat(new Color(0.82f, 0.84f, 0.88f), 0.30f);
                var moss = MakeMat(new Color(0.36f, 0.84f, 0.48f), 0.25f);
                var glow = MakeMat(new Color(0.30f, 0.90f, 1.00f), 0.85f, new Color(0.25f, 0.85f, 1.0f) * 2.2f);
                Part(bodyPivot, "Torso", PrimitiveType.Sphere, stone, new Vector3(0f, 0.90f, 0f), new Vector3(1.06f, 0.98f, 0.86f));
                Part(bodyPivot, "MossCap", PrimitiveType.Sphere, moss, new Vector3(0f, 1.36f, 0f), new Vector3(0.86f, 0.26f, 0.74f));
                Part(bodyPivot, "ArmL", PrimitiveType.Sphere, stone, new Vector3(-0.72f, 0.84f, 0.06f), new Vector3(0.40f, 0.78f, 0.40f));
                Part(bodyPivot, "ArmR", PrimitiveType.Sphere, stone, new Vector3(0.72f, 0.84f, 0.06f), new Vector3(0.40f, 0.78f, 0.40f));
                Part(bodyPivot, "Core", PrimitiveType.Sphere, glow, new Vector3(0f, 0.86f, 0.42f), Vector3.one * 0.26f);
                Part(bodyPivot, "EyeL", PrimitiveType.Sphere, glow, new Vector3(-0.20f, 1.12f, 0.38f), Vector3.one * 0.12f);
                Part(bodyPivot, "EyeR", PrimitiveType.Sphere, glow, new Vector3(0.20f, 1.12f, 0.38f), Vector3.one * 0.12f);
            }

            // World-space HP bar above monster
            hpBarRoot = new GameObject("HpBar").transform;
            hpBarRoot.SetParent(transform, false);
            hpBarRoot.localPosition = new Vector3(0f, archetype == MonsterArchetype.StoneGolem ? 1.85f : 1.15f, 0f);
            Part(hpBarRoot, "Bg", PrimitiveType.Quad, MakeMat(new Color(0.15f, 0.12f, 0.10f)), Vector3.zero, new Vector3(1.06f, 0.16f, 1f));
            var fillGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fillGo.name = "Fill";
            Destroy(fillGo.GetComponent<Collider>());
            fillGo.transform.SetParent(hpBarRoot, false);
            fillGo.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            fillGo.transform.localScale = new Vector3(1f, 0.11f, 1f);
            fillGo.GetComponent<MeshRenderer>().sharedMaterial = MakeMat(new Color(0.95f, 0.34f, 0.36f));
            hpBarFill = fillGo.transform;
            hpBarRoot.gameObject.SetActive(false);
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

        static Material MakeMat(Color color, float smoothness = 0.25f, Color? emission = null)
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
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }
    }
}
