using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    public enum MonsterArchetype { ForestSlime, WildBoar, StoneGolem }

    /// <summary>
    /// Cozy Q-chibi outdoor wild monster with patrol, chase, lunge attack, polished multi-part chibi models,
    /// crisp bordered horizontal HP bar, floating damage numbers, drops and respawn.
    /// Stays inside its outdoor territory and never chases the player into the safe town street.
    /// </summary>
    public class WildMonster : MonoBehaviour
    {
        public static readonly List<WildMonster> All = new List<WildMonster>();

        const float HpBarWidth = 0.96f;
        const float HpBarHeight = 0.088f;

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
        Transform animLegFL, animLegFR, animLegBL, animLegBR;
        Transform animArmL, animArmR;
        Renderer hpFillRenderer;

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
            int dealt = Mathf.Max(1, amount);
            hp = Mathf.Max(0, hp - dealt);
            hitFlashTimer = 0.22f;
            Vector3 push = transform.position - hitFrom;
            push.y = 0f;
            if (push.sqrMagnitude > 0.001f) knockbackVel = push.normalized * 5.2f;
            UpdateHpBar();
            SpawnDamagePopup(dealt);

            if (hp <= 0) Die();
        }

        void SpawnDamagePopup(int dmg)
        {
            var go = new GameObject("DmgPopup");
            float yOff = archetype == MonsterArchetype.StoneGolem ? 2.15f : 1.35f;
            go.transform.position = transform.position + Vector3.up * yOff + new Vector3(Random.Range(-0.18f, 0.18f), 0f, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = $"-{dmg}";
            tm.fontSize = 36;
            tm.characterSize = 0.065f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(1.00f, 0.90f, 0.32f, 1f);
            go.AddComponent<FloatingPopupBehaviour>();
        }

        void Die()
        {
            dead = true;
            respawnTimer = respawnSeconds;
            if (bodyPivot != null) bodyPivot.gameObject.SetActive(false);
            if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);
            TownAudioManager.PlayPickup();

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
            bool moving = false;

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
                    moving = true;
                }
            }
            else
            {
                if (distHome > patrolRadius * 1.3f)
                {
                    MoveTowards(homePosition, moveSpeed * 0.85f, dt);
                    moving = true;
                }
                else if (patrolWait > 0f)
                {
                    patrolWait -= dt;
                }
                else
                {
                    if (Vector3.Distance(transform.position, patrolTarget) < 0.6f)
                    {
                        patrolWait = 1.5f + Random.value * 2f;
                        PickNextPatrol();
                    }
                    else
                    {
                        MoveTowards(patrolTarget, moveSpeed * 0.55f, dt);
                        moving = true;
                    }
                }
            }

            AnimateBody(dt, chasing, moving);
            OrientHpBar();
        }

        void MoveTowards(Vector3 target, float speed, float dt)
        {
            Vector3 d = target - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            Vector3 next = transform.position + d.normalized * (speed * dt);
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

        void AnimateBody(float dt, bool active, bool moving)
        {
            if (bodyPivot == null) return;
            hopPhase += dt * (active ? 9.0f : (moving ? 5.2f : 3.2f));
            float hop = archetype == MonsterArchetype.ForestSlime
                ? Mathf.Abs(Mathf.Sin(hopPhase)) * (moving ? 0.28f : 0.14f)
                : (moving ? Mathf.Abs(Mathf.Sin(hopPhase)) * 0.08f : Mathf.Sin(hopPhase) * 0.02f);
            bodyPivot.localPosition = new Vector3(0f, hop, 0f);
            float squash = hitFlashTimer > 0f ? 1.24f : 1f + Mathf.Sin(hopPhase * 2f) * (archetype == MonsterArchetype.ForestSlime ? 0.09f : 0.025f);
            bodyPivot.localScale = new Vector3(squash, 1f / Mathf.Sqrt(squash), squash);

            if (animLegFL != null)
            {
                float swing = moving ? Mathf.Sin(hopPhase * 1.4f) * 32f : 0f;
                animLegFL.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (animLegFR != null) animLegFR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                if (animLegBL != null) animLegBL.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                if (animLegBR != null) animLegBR.localRotation = Quaternion.Euler(swing, 0f, 0f);
            }
            if (animArmL != null && animArmR != null)
            {
                float armSwing = moving ? Mathf.Sin(hopPhase) * 24f : Mathf.Sin(hopPhase) * 6f;
                animArmL.localRotation = Quaternion.Euler(armSwing, 0f, -8f);
                animArmR.localRotation = Quaternion.Euler(-armSwing, 0f, 8f);
            }
        }

        void UpdateHpBar()
        {
            if (hpBarRoot == null || hpBarFill == null) return;
            bool show = !dead && hp < maxHp;
            hpBarRoot.gameObject.SetActive(show);
            float pct = maxHp > 0 ? Mathf.Clamp01((float)hp / maxHp) : 0f;
            // Strictly preserve HpBarHeight on Y so the horizontal bar NEVER stretches vertically!
            float fillW = Mathf.Max(0.001f, HpBarWidth * pct);
            hpBarFill.localScale = new Vector3(fillW, HpBarHeight, 1f);
            hpBarFill.localPosition = new Vector3((fillW - HpBarWidth) * 0.5f, 0f, -0.015f);
            if (hpFillRenderer != null && hpFillRenderer.sharedMaterial != null)
            {
                Color c = pct > 0.5f ? new Color(0.28f, 0.86f, 0.54f, 1f)
                    : (pct > 0.25f ? new Color(1.00f, 0.78f, 0.26f, 1f) : new Color(0.96f, 0.34f, 0.34f, 1f));
                if (hpFillRenderer.sharedMaterial.HasProperty("_BaseColor")) hpFillRenderer.sharedMaterial.SetColor("_BaseColor", c);
                hpFillRenderer.sharedMaterial.color = c;
            }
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
                if (hpBarRoot != null)
                {
                    hpBarFill = hpBarRoot.Find("Fill");
                    if (hpBarFill != null) hpFillRenderer = hpBarFill.GetComponent<Renderer>();
                }
                return;
            }

            bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(transform, false);
            var dark = MakeMat(new Color(0.14f, 0.10f, 0.16f), 0.85f);
            var cream = MakeMat(new Color(1.00f, 0.96f, 0.88f), 0.24f);
            var shine = MakeMat(Color.white, 0.95f, Color.white * 0.45f);
            var blush = MakeMat(new Color(1.00f, 0.54f, 0.66f), 0.25f);

            if (archetype == MonsterArchetype.ForestSlime)
            {
                // Plump, layered glossy mint-aqua jelly chibi slime with rim skirt, glossy sheen, leaf sprout & smiling face!
                var jelly = MakeMat(new Color(0.26f, 0.88f, 0.68f), 0.85f);
                var jellyLight = MakeMat(new Color(0.56f, 0.98f, 0.84f), 0.90f);
                var sprout = MakeMat(new Color(0.42f, 0.88f, 0.28f), 0.30f);
                var stem = MakeMat(new Color(0.32f, 0.72f, 0.22f), 0.25f);
                var smileMat = MakeMat(new Color(0.18f, 0.42f, 0.36f), 0.3f);

                Part(bodyPivot, "BaseSkirt", PrimitiveType.Sphere, jelly, new Vector3(0f, 0.14f, 0f), new Vector3(1.04f, 0.28f, 1.04f));
                Part(bodyPivot, "Dome", PrimitiveType.Sphere, jelly, new Vector3(0f, 0.40f, 0f), new Vector3(0.92f, 0.72f, 0.92f));
                Part(bodyPivot, "GlossPatch", PrimitiveType.Sphere, jellyLight, new Vector3(-0.20f, 0.62f, 0.26f), new Vector3(0.24f, 0.14f, 0.14f), new Vector3(25f, -20f, 25f));
                Part(bodyPivot, "TopCrown", PrimitiveType.Sphere, jellyLight, new Vector3(0f, 0.74f, 0f), new Vector3(0.34f, 0.20f, 0.34f));
                Part(bodyPivot, "Stem", PrimitiveType.Capsule, stem, new Vector3(0f, 0.84f, 0f), new Vector3(0.05f, 0.08f, 0.05f));
                Part(bodyPivot, "LeafA", PrimitiveType.Sphere, sprout, new Vector3(-0.11f, 0.90f, 0f), new Vector3(0.22f, 0.06f, 0.12f), new Vector3(0f, 0f, 26f));
                Part(bodyPivot, "LeafB", PrimitiveType.Sphere, sprout, new Vector3(0.11f, 0.90f, 0f), new Vector3(0.22f, 0.06f, 0.12f), new Vector3(0f, 0f, -26f));
                Part(bodyPivot, "EyeL", PrimitiveType.Sphere, dark, new Vector3(-0.18f, 0.44f, 0.41f), new Vector3(0.11f, 0.14f, 0.07f));
                Part(bodyPivot, "EyeR", PrimitiveType.Sphere, dark, new Vector3(0.18f, 0.44f, 0.41f), new Vector3(0.11f, 0.14f, 0.07f));
                Part(bodyPivot, "EyeShineL", PrimitiveType.Sphere, shine, new Vector3(-0.20f, 0.48f, 0.45f), Vector3.one * 0.042f);
                Part(bodyPivot, "EyeShineR", PrimitiveType.Sphere, shine, new Vector3(0.20f, 0.48f, 0.45f), Vector3.one * 0.042f);
                Part(bodyPivot, "EyeSubL", PrimitiveType.Sphere, shine, new Vector3(-0.15f, 0.40f, 0.45f), Vector3.one * 0.022f);
                Part(bodyPivot, "EyeSubR", PrimitiveType.Sphere, shine, new Vector3(0.15f, 0.40f, 0.45f), Vector3.one * 0.022f);
                Part(bodyPivot, "BlushL", PrimitiveType.Sphere, blush, new Vector3(-0.28f, 0.35f, 0.36f), new Vector3(0.13f, 0.07f, 0.05f));
                Part(bodyPivot, "BlushR", PrimitiveType.Sphere, blush, new Vector3(0.28f, 0.35f, 0.36f), new Vector3(0.13f, 0.07f, 0.05f));
                Part(bodyPivot, "Mouth", PrimitiveType.Sphere, smileMat, new Vector3(0f, 0.34f, 0.44f), new Vector3(0.11f, 0.045f, 0.04f));
            }
            else if (archetype == MonsterArchetype.WildBoar)
            {
                // Plump caramel chibi boar with 4 animated stubby legs, mane stripe, curly tail, rosy snout & white tusks!
                var fur = MakeMat(new Color(0.76f, 0.44f, 0.28f), 0.22f);
                var furDark = MakeMat(new Color(0.52f, 0.28f, 0.18f), 0.24f);
                var belly = MakeMat(new Color(0.92f, 0.72f, 0.56f), 0.22f);
                var snout = MakeMat(new Color(1.00f, 0.72f, 0.72f), 0.32f);

                Part(bodyPivot, "Torso", PrimitiveType.Sphere, fur, new Vector3(0f, 0.54f, 0f), new Vector3(0.84f, 0.66f, 1.08f));
                Part(bodyPivot, "Belly", PrimitiveType.Sphere, belly, new Vector3(0f, 0.44f, 0f), new Vector3(0.68f, 0.40f, 0.86f));
                Part(bodyPivot, "Mane", PrimitiveType.Sphere, furDark, new Vector3(0f, 0.84f, 0.12f), new Vector3(0.26f, 0.22f, 0.72f));
                Part(bodyPivot, "Tail", PrimitiveType.Sphere, furDark, new Vector3(0f, 0.58f, -0.56f), new Vector3(0.14f, 0.14f, 0.18f));
                Part(bodyPivot, "Head", PrimitiveType.Sphere, fur, new Vector3(0f, 0.62f, 0.48f), new Vector3(0.60f, 0.54f, 0.52f));
                Part(bodyPivot, "EarL", PrimitiveType.Sphere, furDark, new Vector3(-0.25f, 0.86f, 0.44f), new Vector3(0.17f, 0.23f, 0.10f), new Vector3(0f, 0f, 24f));
                Part(bodyPivot, "EarR", PrimitiveType.Sphere, furDark, new Vector3(0.25f, 0.86f, 0.44f), new Vector3(0.17f, 0.23f, 0.10f), new Vector3(0f, 0f, -24f));
                Part(bodyPivot, "Snout", PrimitiveType.Sphere, snout, new Vector3(0f, 0.54f, 0.75f), new Vector3(0.34f, 0.23f, 0.20f));
                Part(bodyPivot, "NostrilL", PrimitiveType.Sphere, dark, new Vector3(-0.07f, 0.55f, 0.84f), Vector3.one * 0.045f);
                Part(bodyPivot, "NostrilR", PrimitiveType.Sphere, dark, new Vector3(0.07f, 0.55f, 0.84f), Vector3.one * 0.045f);
                Part(bodyPivot, "TuskL", PrimitiveType.Capsule, cream, new Vector3(-0.19f, 0.55f, 0.75f), new Vector3(0.075f, 0.14f, 0.075f), new Vector3(24f, 0f, 18f));
                Part(bodyPivot, "TuskR", PrimitiveType.Capsule, cream, new Vector3(0.19f, 0.55f, 0.75f), new Vector3(0.075f, 0.14f, 0.075f), new Vector3(24f, 0f, -18f));
                Part(bodyPivot, "EyeL", PrimitiveType.Sphere, dark, new Vector3(-0.18f, 0.68f, 0.68f), new Vector3(0.10f, 0.12f, 0.06f));
                Part(bodyPivot, "EyeR", PrimitiveType.Sphere, dark, new Vector3(0.18f, 0.68f, 0.68f), new Vector3(0.10f, 0.12f, 0.06f));
                Part(bodyPivot, "EyeShineL", PrimitiveType.Sphere, shine, new Vector3(-0.20f, 0.71f, 0.71f), Vector3.one * 0.036f);
                Part(bodyPivot, "EyeShineR", PrimitiveType.Sphere, shine, new Vector3(0.20f, 0.71f, 0.71f), Vector3.one * 0.036f);
                Part(bodyPivot, "BlushL", PrimitiveType.Sphere, blush, new Vector3(-0.27f, 0.60f, 0.64f), new Vector3(0.11f, 0.06f, 0.05f));
                Part(bodyPivot, "BlushR", PrimitiveType.Sphere, blush, new Vector3(0.27f, 0.60f, 0.64f), new Vector3(0.11f, 0.06f, 0.05f));

                animLegFL = MakeMonsterLeg(bodyPivot, "LegFL", new Vector3(-0.24f, 0.34f, 0.28f), furDark, dark);
                animLegFR = MakeMonsterLeg(bodyPivot, "LegFR", new Vector3(0.24f, 0.34f, 0.28f), furDark, dark);
                animLegBL = MakeMonsterLeg(bodyPivot, "LegBL", new Vector3(-0.24f, 0.34f, -0.28f), furDark, dark);
                animLegBR = MakeMonsterLeg(bodyPivot, "LegBR", new Vector3(0.24f, 0.34f, -0.28f), furDark, dark);
            }
            else
            {
                // Cute ancient mossy crystal golem with animated boulder arms, golden rune collar, flower moss crown & glowing crystal core!
                var stone = MakeMat(new Color(0.84f, 0.85f, 0.90f), 0.32f);
                var stoneDark = MakeMat(new Color(0.62f, 0.65f, 0.72f), 0.28f);
                var moss = MakeMat(new Color(0.36f, 0.84f, 0.48f), 0.25f);
                var gold = MakeMat(new Color(1.00f, 0.82f, 0.30f), 0.65f);
                var glow = MakeMat(new Color(0.28f, 0.92f, 1.00f), 0.90f, new Color(0.25f, 0.88f, 1.0f) * 2.0f);

                Part(bodyPivot, "BaseLegs", PrimitiveType.Sphere, stoneDark, new Vector3(-0.26f, 0.24f, 0f), new Vector3(0.38f, 0.44f, 0.42f));
                Part(bodyPivot, "BaseLegsR", PrimitiveType.Sphere, stoneDark, new Vector3(0.26f, 0.24f, 0f), new Vector3(0.38f, 0.44f, 0.42f));
                Part(bodyPivot, "Torso", PrimitiveType.Sphere, stone, new Vector3(0f, 0.92f, 0f), new Vector3(1.08f, 0.96f, 0.88f));
                Part(bodyPivot, "RuneRing", PrimitiveType.Sphere, gold, new Vector3(0f, 0.88f, 0.36f), new Vector3(0.42f, 0.42f, 0.14f));
                Part(bodyPivot, "Core", PrimitiveType.Sphere, glow, new Vector3(0f, 0.88f, 0.44f), Vector3.one * 0.26f);
                Part(bodyPivot, "MossCap", PrimitiveType.Sphere, moss, new Vector3(0f, 1.38f, 0f), new Vector3(0.88f, 0.28f, 0.76f));
                Part(bodyPivot, "CrownFlower", PrimitiveType.Sphere, blush, new Vector3(0.22f, 1.50f, 0.14f), Vector3.one * 0.16f);
                Part(bodyPivot, "EyeL", PrimitiveType.Sphere, glow, new Vector3(-0.22f, 1.14f, 0.39f), new Vector3(0.14f, 0.12f, 0.08f));
                Part(bodyPivot, "EyeR", PrimitiveType.Sphere, glow, new Vector3(0.22f, 1.14f, 0.39f), new Vector3(0.14f, 0.12f, 0.08f));

                animArmL = new GameObject("ArmLPivot").transform;
                animArmL.SetParent(bodyPivot, false);
                animArmL.localPosition = new Vector3(-0.68f, 1.05f, 0.04f);
                Part(animArmL, "Shoulder", PrimitiveType.Sphere, moss, Vector3.zero, new Vector3(0.38f, 0.32f, 0.38f));
                Part(animArmL, "Fist", PrimitiveType.Sphere, stone, new Vector3(-0.08f, -0.34f, 0.06f), new Vector3(0.42f, 0.56f, 0.42f));

                animArmR = new GameObject("ArmRPivot").transform;
                animArmR.SetParent(bodyPivot, false);
                animArmR.localPosition = new Vector3(0.68f, 1.05f, 0.04f);
                Part(animArmR, "Shoulder", PrimitiveType.Sphere, moss, Vector3.zero, new Vector3(0.38f, 0.32f, 0.38f));
                Part(animArmR, "Fist", PrimitiveType.Sphere, stone, new Vector3(0.08f, -0.34f, 0.06f), new Vector3(0.42f, 0.56f, 0.42f));
            }

            // Crisp, cleanly bordered horizontal 3D HP bar (never deforms vertically!)
            hpBarRoot = new GameObject("HpBar").transform;
            hpBarRoot.SetParent(transform, false);
            hpBarRoot.localPosition = new Vector3(0f, archetype == MonsterArchetype.StoneGolem ? 1.88f : 1.24f, 0f);
            Part(hpBarRoot, "Border", PrimitiveType.Quad, MakeUnlitMat(new Color(0.98f, 0.94f, 0.84f, 1f)), new Vector3(0f, 0f, 0.006f), new Vector3(HpBarWidth + 0.10f, HpBarHeight + 0.065f, 1f));
            Part(hpBarRoot, "Bg", PrimitiveType.Quad, MakeUnlitMat(new Color(0.18f, 0.13f, 0.10f, 1f)), Vector3.zero, new Vector3(HpBarWidth + 0.03f, HpBarHeight + 0.025f, 1f));
            var fillGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fillGo.name = "Fill";
            Destroy(fillGo.GetComponent<Collider>());
            fillGo.transform.SetParent(hpBarRoot, false);
            fillGo.transform.localPosition = new Vector3(0f, 0f, -0.015f);
            fillGo.transform.localScale = new Vector3(HpBarWidth, HpBarHeight, 1f);
            hpFillRenderer = fillGo.GetComponent<MeshRenderer>();
            hpFillRenderer.sharedMaterial = MakeUnlitMat(new Color(0.28f, 0.86f, 0.54f, 1f));
            hpFillRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hpFillRenderer.receiveShadows = false;
            hpBarFill = fillGo.transform;
            hpBarRoot.gameObject.SetActive(false);
        }

        static Transform MakeMonsterLeg(Transform parent, string name, Vector3 pos, Material legMat, Material hoofMat)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = pos;
            Part(pivot, "Upper", PrimitiveType.Capsule, legMat, new Vector3(0f, -0.14f, 0f), new Vector3(0.16f, 0.14f, 0.16f));
            Part(pivot, "Hoof", PrimitiveType.Sphere, hoofMat, new Vector3(0f, -0.26f, 0.02f), new Vector3(0.16f, 0.10f, 0.18f));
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
            var r = go.GetComponent<MeshRenderer>();
            if (mat != null) r.sharedMaterial = mat;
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

        static Material MakeUnlitMat(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("TownPrototype/ChibiToon")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("UI/Default");
            if (shader == null) return null;
            var m = new Material(shader) { color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            return m;
        }

        sealed class FloatingPopupBehaviour : MonoBehaviour
        {
            float life = 0.72f;
            float age;
            TextMesh tm;

            void Awake() => tm = GetComponent<TextMesh>();

            void Update()
            {
                age += Time.deltaTime;
                transform.position += Vector3.up * (1.25f * Time.deltaTime);
                if (Camera.main != null) transform.rotation = Camera.main.transform.rotation;
                if (tm != null)
                {
                    var c = tm.color;
                    c.a = Mathf.Clamp01(1f - age / life);
                    tm.color = c;
                }
                if (age >= life) Destroy(gameObject);
            }
        }
    }
}
