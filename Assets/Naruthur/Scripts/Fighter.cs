using System.Collections.Generic;
using UnityEngine;

namespace Naruthur
{
    /// <summary>
    /// Shared combat body for the player, CPU opponents and shadow clones.
    /// Controllers (PlayerController / AIController) only write inputs and call the action methods.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class Fighter : MonoBehaviour
    {
        public static readonly List<Fighter> All = new List<Fighter>();

        public CharacterDef def;
        public int team;
        public bool isPlayer, isClone;
        public float hp, maxHp, chakra, maxChakra;
        public float outScale = 1f;          // difficulty damage scaling
        public float lifeTime = -1f;         // clones expire
        public Fighter summoner;
        public Fighter lastAttacker;
        public float lastHurtTime = -100f;
        public bool Dead { get; private set; }

        // Inputs written by controllers.
        [HideInInspector] public Vector3 moveInput;
        [HideInInspector] public bool sprintInput, blockInput, chargeInput;
        [HideInInspector] public Fighter lockTarget;
        [HideInInspector] public Vector3 aimDir = Vector3.forward;

        public readonly float[] cooldowns = new float[3];
        public NinjaAnimator anim;

        public float powerMult = 1f, defenseMult = 1f, speedMult = 1f;
        public float DmgMult => def.power * powerMult * outScale;

        CharacterController cc;
        float vy;
        bool grounded;
        int airJumps;
        Vector3 knock, lastHoriz;
        float stunT, attackT, attackCd, comboT, castT, dodgeT, dodgeCd, invulnT, hitAnimT, spinT;
        int comboStep;
        bool hitPending, charging, blocking;
        Vector3 dodgeDir;
        Jutsu pendingJutsu;
        Fighter pendingTarget;

        Jutsu dashJutsu;
        Fighter dashTarget;
        float jutsuDashT, trailT;
        GameObject handOrb;

        BuffType buffType;
        float buffT, buffDrain;
        GameObject buffAura, chargeAura;

        float burnT, burnDps, burnFxT;
        Fighter burnSource;

        const float AttackDur = 0.38f;
        const float Gravity = 32f;

        public bool IsAttacking => attackT > 0f || jutsuDashT > 0f;
        public bool IsBlocking => blocking;
        public bool IsCharging => charging;
        public bool IsCasting => castT > 0f;
        public bool IsStunned => stunT > 0f;
        public bool Grounded => grounded;
        public Vector3 Center => transform.position + Vector3.up * 1.1f;
        public Vector3 Velocity => lastHoriz;

        void Awake() => cc = GetComponent<CharacterController>();
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        public void Init(CharacterDef d, int team, bool isPlayer, bool clone)
        {
            def = d;
            this.team = team;
            this.isPlayer = isPlayer;
            isClone = clone;
            maxHp = d.hp * (clone ? 0.3f : 1f);
            hp = maxHp;
            maxChakra = d.chakra;
            chakra = clone ? maxChakra * 0.5f : maxChakra;
            if (cc == null) cc = GetComponent<CharacterController>();
            cc.height = 2f;
            cc.radius = 0.4f;
            cc.center = new Vector3(0, 1f, 0);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.45f;
            cc.skinWidth = 0.05f;
            anim = NinjaBuilder.Build(transform, d);
        }

        public bool IsEnemy(Fighter o) => o != null && o != this && o.team != team;

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Tick(dt);

            if (Dead)
            {
                if (grounded && vy < 0) vy = -2f;
                vy -= Gravity * dt;
                knock = Vector3.MoveTowards(knock, Vector3.zero, 20f * dt);
                cc.Move((knock + Vector3.up * vy) * dt);
                grounded = cc.isGrounded;
                FeedAnim(Vector3.zero);
                return;
            }

            if (lifeTime > 0f)
            {
                lifeTime -= dt;
                if (lifeTime <= 0f) { Vanish(); return; }
            }

            bool free = stunT <= 0f && castT <= 0f && jutsuDashT <= 0f && dodgeT <= 0f;
            charging = chargeInput && free && grounded && attackT <= 0f;
            blocking = blockInput && free && !charging && attackT <= 0f;

            chakra = Mathf.Min(maxChakra, chakra + (charging ? 32f : 2.5f) * dt);
            UpdateAuras();
            UpdateBuffAndBurn(dt);
            if (Dead) return;

            if (castT > 0f)
            {
                if (pendingTarget && !pendingTarget.Dead) FaceTowards(pendingTarget.transform.position, dt * 3f);
                castT -= dt;
                if (castT <= 0f && pendingJutsu != null)
                {
                    var j = pendingJutsu;
                    pendingJutsu = null;
                    JutsuSystem.Execute(this, j, pendingTarget != null && !pendingTarget.Dead ? pendingTarget : null);
                }
            }

            if (hitPending && attackT <= AttackDur - 0.13f) { hitPending = false; ResolveMelee(); }

            Vector3 horiz;
            if (jutsuDashT > 0f) horiz = DashUpdate(dt);
            else if (dodgeT > 0f) horiz = dodgeDir * 24f;
            else if (!free || charging) horiz = Vector3.zero;
            else if (attackT > 0f) horiz = transform.forward * (comboStep == 2 ? 3f : 1.5f);
            else
            {
                float spd = def.speed * speedMult * (sprintInput ? 1.6f : 1f);
                if (blocking) spd *= 0.35f;
                horiz = Vector3.ClampMagnitude(moveInput.Flat(), 1f) * spd;
            }

            if (grounded && vy < 0f) vy = -2f;
            vy -= Gravity * dt;
            Vector3 motion = (horiz + knock) * dt;
            motion.y = vy * dt;
            cc.Move(motion);
            grounded = cc.isGrounded;
            if (grounded) airJumps = 0;
            if (!grounded && vy > 0f && (cc.collisionFlags & CollisionFlags.Above) != 0) vy = 0f;
            knock = Vector3.MoveTowards(knock, Vector3.zero, (grounded ? 40f : 12f) * dt);
            lastHoriz = horiz;

            // Facing
            Fighter faceT = lockTarget != null && !lockTarget.Dead ? lockTarget : null;
            if ((attackT > 0f || blocking || castT > 0f) && faceT != null) FaceTowards(faceT.transform.position, dt);
            else if (jutsuDashT <= 0f && horiz.sqrMagnitude > 0.1f && dodgeT <= 0f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(horiz.Flat()), 900f * dt);

            if (transform.position.y < -30f) ResetToGround();
            FeedAnim(horiz);
        }

        void Tick(float dt)
        {
            stunT -= dt; attackT -= dt; attackCd -= dt; comboT -= dt; dodgeT -= dt; dodgeCd -= dt;
            invulnT -= dt; hitAnimT -= dt; spinT -= dt;
            for (int i = 0; i < cooldowns.Length; i++) cooldowns[i] = Mathf.Max(0f, cooldowns[i] - dt);
        }

        void FeedAnim(Vector3 horiz)
        {
            if (anim == null) return;
            anim.speed01 = Mathf.Clamp01(horiz.magnitude / Mathf.Max(1f, def.speed));
            anim.sprinting = sprintInput && horiz.sqrMagnitude > 4f && jutsuDashT <= 0f;
            anim.grounded = grounded;
            anim.vy = vy;
            anim.casting = castT > 0f;
            anim.blocking = blocking;
            anim.charging = charging;
            anim.hitT = hitAnimT;
            anim.dead = Dead;
            anim.spinT = spinT;
            if (jutsuDashT > 0f) { anim.attackStep = 3; anim.attackT = 0.4f; }
            else if (attackT > 0f) { anim.attackStep = comboStep; anim.attackT = 1f - attackT / AttackDur; }
            else anim.attackT = -1f;
        }

        // ---------------------------------------------------------------- actions

        public void Jump()
        {
            if (Dead || stunT > 0f || castT > 0f || jutsuDashT > 0f || charging) return;
            if (grounded) { vy = 13f; grounded = false; Sfx.Play(Sfx.jump, transform.position, 0.5f); }
            else if (airJumps < 1)
            {
                airJumps++;
                vy = 12f;
                Fx.Poof(transform.position, 0.6f);
                Sfx.Play(Sfx.jump, transform.position, 0.5f);
            }
        }

        public void Attack()
        {
            if (Dead || stunT > 0f || castT > 0f || jutsuDashT > 0f || dodgeT > 0f || charging || attackCd > 0f) return;
            comboStep = comboT > 0f ? (comboStep + 1) % 3 : 0;
            attackT = AttackDur;
            hitPending = true;
            attackCd = comboStep == 2 ? 0.55f : 0.28f;
            comboT = 0.75f;
            var t = lockTarget != null && !lockTarget.Dead && Vector3.Distance(lockTarget.transform.position, transform.position) < 5f
                ? lockTarget : NearestEnemy(4.5f);
            if (t) FaceTowards(t.transform.position, 1f);
            Sfx.Play(Sfx.swing, transform.position, 0.5f);
        }

        void ResolveMelee()
        {
            bool heavy = comboStep == 2;
            for (int i = 0; i < All.Count; i++)
            {
                var e = All[i];
                if (!IsEnemy(e) || e.Dead) continue;
                Vector3 to = e.transform.position - transform.position;
                if (Mathf.Abs(to.y) > 2.2f) continue;
                to.y = 0f;
                float d = to.magnitude;
                if (d > 2.4f) continue;
                if (d > 0.3f && Vector3.Angle(transform.forward, to) > 75f) continue;
                Vector3 kv = transform.forward * (heavy ? 13f : 2.5f);
                if (heavy) kv.y = 5f;
                e.TakeDamage(38f * DmgMult * (heavy ? 1.7f : 1f), this, kv, heavy ? 0.6f : 0.3f);
                chakra = Mathf.Min(maxChakra, chakra + 2f);
                Fx.Spark(e.Center + Vector3.up * 0.2f, heavy ? new Color(1f, 0.8f, 0.3f) : Color.white);
            }
        }

        public void Dodge(Vector3 dir)
        {
            if (Dead || stunT > 0f || castT > 0f || jutsuDashT > 0f || dodgeCd > 0f || chakra < 8f) return;
            chakra -= 8f;
            dir = dir.Flat();
            dodgeDir = dir.sqrMagnitude > 0.01f ? dir.normalized : -transform.forward;
            dodgeT = 0.22f;
            invulnT = 0.3f;
            dodgeCd = 0.55f;
            attackT = 0f;
            hitPending = false;
            Fx.Poof(Center, 0.7f);
            Sfx.Play(Sfx.swing, transform.position, 0.6f);
        }

        public bool CastJutsu(int i)
        {
            if (i < 0 || i >= def.jutsus.Length) return false;
            var j = def.jutsus[i];
            if (isClone && j.kind == JutsuKind.Clones) return false;
            if (Dead || stunT > 0f || castT > 0f || jutsuDashT > 0f || dodgeT > 0f) return false;
            if (cooldowns[i] > 0f || chakra < j.cost) return false;
            chakra -= j.cost;
            cooldowns[i] = j.cooldown;
            pendingJutsu = j;
            pendingTarget = FindTarget(j.range * 1.2f);
            castT = j.castTime;
            attackT = 0f;
            hitPending = false;
            if (castT <= 0f) castT = 0.01f;
            GameManager.Instance?.Callout(this, j.name);
            Sfx.Play(Sfx.jutsu, transform.position, 0.6f);
            return true;
        }

        // ---------------------------------------------------------------- damage

        public void TakeDamage(float dmg, Fighter src, Vector3 knockVec, float stun, bool unblockable = false)
        {
            if (Dead || invulnT > 0f) return;
            if (src != null) lastAttacker = src;
            lastHurtTime = Time.time;

            bool blocked = false;
            if (blocking && !unblockable && src != null)
            {
                Vector3 to = (src.transform.position - transform.position).Flat();
                if (to.sqrMagnitude < 0.01f || Vector3.Dot(transform.forward, to.normalized) > 0.2f) blocked = true;
            }

            if (blocked)
            {
                dmg *= 0.15f;
                chakra -= 6f;
                stun = 0f;
                knockVec *= 0.25f;
                Fx.Spark(Center + transform.forward * 0.5f, new Color(0.6f, 0.8f, 1f));
                Sfx.Play(Sfx.block, transform.position, 0.8f);
                if (chakra <= 0f)
                {
                    chakra = 0f;
                    blocking = false;
                    stunT = 1f;
                    GameManager.Instance?.FloatText(Center + Vector3.up, "GUARD BREAK", new Color(1f, 0.5f, 0.2f), 30f);
                }
            }
            else
            {
                if (stun > 0f)
                {
                    stunT = Mathf.Max(stunT, stun);
                    attackT = 0f;
                    hitPending = false;
                    if (castT > 0f) { castT = 0f; pendingJutsu = null; }
                }
                hitAnimT = 0.25f;
                Sfx.Play(dmg > 90f ? Sfx.heavy : Sfx.hit, transform.position, 0.8f);
            }

            dmg *= defenseMult / def.defense;
            hp -= dmg;
            GameManager.Instance?.DamageNumber(this, dmg, blocked);

            knock += knockVec.Flat();
            if (knockVec.y > 0f) { vy = Mathf.Max(vy, knockVec.y); grounded = false; }

            if (isPlayer || (src != null && src.isPlayer)) GameManager.Instance?.CamShake(Mathf.Clamp(dmg / 200f, 0.05f, 0.5f));

            var ai = GetComponent<AIController>();
            if (ai != null) ai.OnHurt(src);

            if (hp <= 0f) Die();
        }

        public void Stun(float t)
        {
            if (Dead) return;
            stunT = Mathf.Max(stunT, t);
            castT = 0f;
            pendingJutsu = null;
            attackT = 0f;
        }

        public void Heal(float amount)
        {
            if (Dead) return;
            float before = hp;
            hp = Mathf.Min(maxHp, hp + amount);
            GameManager.Instance?.FloatText(Center + Vector3.up, "+" + Mathf.RoundToInt(hp - before), new Color(0.4f, 1f, 0.5f), 30f);
        }

        public void ApplyBurn(float dps, float dur, Fighter src)
        {
            burnDps = dps;
            burnT = dur;
            burnSource = src;
        }

        public void ApplyBuff(Jutsu j)
        {
            ClearBuff();
            buffType = j.buff;
            buffT = j.duration;
            buffDrain = j.selfDrain;
            if (buffType == BuffType.Power) { powerMult = 1.6f; speedMult = 1.35f; }
            else if (buffType == BuffType.Defense) defenseMult = 0.3f;
            var c = j.color; c.a = 0.28f;
            buffAura = MakeAura(c, 2.6f);
            Fx.Ring(transform.position + Vector3.up * 0.2f, j.color, 4f);
        }

        void ClearBuff()
        {
            buffType = BuffType.None;
            buffT = 0f;
            powerMult = 1f; defenseMult = 1f; speedMult = 1f;
            if (buffAura) Destroy(buffAura);
        }

        void UpdateBuffAndBurn(float dt)
        {
            if (buffType != BuffType.None)
            {
                buffT -= dt;
                if (buffDrain > 0f) hp = Mathf.Max(1f, hp - buffDrain * dt);
                if (buffAura) buffAura.transform.localScale = Vector3.one * (2.6f + Mathf.Sin(Time.time * 12f) * 0.12f);
                if (buffT <= 0f) ClearBuff();
            }
            if (burnT > 0f)
            {
                burnT -= dt;
                hp -= burnDps * dt * defenseMult / def.defense;
                burnFxT -= dt;
                if (burnFxT <= 0f)
                {
                    burnFxT = 0.08f;
                    Vector3 p = transform.position + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.2f, 1.8f), Random.Range(-0.4f, 0.4f));
                    Fx.Sphere(p, new Color(0.08f, 0.02f, 0.1f), 0.45f, 0.1f, 0.5f, 0f, Vector3.up * 2.5f);
                }
                if (hp <= 0f) { lastAttacker = burnSource; Die(); }
            }
        }

        GameObject MakeAura(Color c, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 1.05f;
            go.transform.localScale = new Vector3(size * 0.75f, size, size * 0.75f);
            go.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(c, 1.5f);
            Shapes.NoShadow(go);
            return go;
        }

        void UpdateAuras()
        {
            if (charging && chargeAura == null) chargeAura = MakeAura(new Color(0.3f, 0.6f, 1f, 0.25f), 2.4f);
            if (chargeAura != null)
            {
                chargeAura.SetActive(charging);
                if (charging)
                    chargeAura.transform.localScale = new Vector3(1.8f, 2.4f, 1.8f) * (1f + Mathf.Sin(Time.time * 20f) * 0.06f);
            }
        }

        void Die()
        {
            if (Dead) return;
            Dead = true;
            hp = 0f;
            blocking = charging = false;
            castT = 0f; jutsuDashT = 0f; burnT = 0f;
            pendingJutsu = null;
            ClearBuff();
            if (chargeAura) chargeAura.SetActive(false);
            if (handOrb) Destroy(handOrb);
            GameManager.Instance?.OnFighterDied(this);
            if (isClone) Vanish();
        }

        void Vanish()
        {
            Fx.Poof(Center, 1.4f);
            Sfx.Play(Sfx.poof, transform.position, 0.6f);
            if (!Dead) { Dead = true; hp = 0f; }
            Destroy(gameObject);
        }

        public void Revive(Vector3 pos, float yaw)
        {
            Dead = false;
            hp = maxHp;
            chakra = maxChakra;
            stunT = attackT = castT = dodgeT = jutsuDashT = burnT = 0f;
            knock = Vector3.zero;
            vy = 0f;
            for (int i = 0; i < cooldowns.Length; i++) cooldowns[i] = 0f;
            Teleport(pos, Quaternion.Euler(0, yaw, 0));
            Fx.Poof(Center, 1.2f);
        }

        // ---------------------------------------------------------------- jutsu helpers

        public void StartJutsuDash(Jutsu j, Fighter t)
        {
            dashJutsu = j;
            dashTarget = t;
            jutsuDashT = j.range / 32f + 0.15f;
            if (t) FaceTowards(t.transform.position, 1f);
            if (handOrb) Destroy(handOrb);
            handOrb = Fx.Attached(anim.handR, j.color, 0.55f * j.size);
            Sfx.Play(Sfx.charge, transform.position, 0.7f);
        }

        Vector3 DashUpdate(float dt)
        {
            jutsuDashT -= dt;
            Vector3 dir = transform.forward;
            if (dashTarget && !dashTarget.Dead)
            {
                Vector3 to = (dashTarget.transform.position - transform.position).Flat();
                if (to.sqrMagnitude > 0.01f)
                {
                    dir = to.normalized;
                    transform.rotation = Quaternion.LookRotation(dir);
                }
            }

            trailT -= dt;
            if (trailT <= 0f && anim)
            {
                trailT = 0.03f;
                Fx.Sphere(anim.handR.position, dashJutsu.color, 0.45f * dashJutsu.size, 0.05f, 0.25f, 2.5f);
            }

            for (int i = 0; i < All.Count; i++)
            {
                var e = All[i];
                if (!IsEnemy(e) || e.Dead) continue;
                Vector3 d = e.transform.position - (transform.position + dir * 0.7f);
                if (Mathf.Abs(d.y) > 2.5f || d.Flat().magnitude > 1.7f) continue;
                Vector3 kv = dir * 18f;
                kv.y = dashJutsu.launch ? 15f : 6f;
                e.TakeDamage(dashJutsu.damage * DmgMult, this, kv, 1f);
                Fx.Burst(e.Center, dashJutsu.color, 2.5f);
                Sfx.Play(Sfx.boom, transform.position, 0.9f);
                EndDash();
                return Vector3.zero;
            }

            if (jutsuDashT <= 0f)
            {
                if (anim) Fx.Burst(anim.handR.position, dashJutsu.color, 1f, 4);
                EndDash();
            }
            return dir * 32f;
        }

        void EndDash()
        {
            jutsuDashT = 0f;
            if (handOrb) Destroy(handOrb);
            attackCd = 0.3f;
        }

        public void StartSpin(float t) => spinT = t;

        public void Teleport(Vector3 pos, Quaternion rot)
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.world != null)
                pos.y = Mathf.Max(pos.y, gm.world.Ground(pos.x, pos.z), gm.world.water) + 0.1f;
            cc.enabled = false;
            transform.SetPositionAndRotation(pos, rot);
            cc.enabled = true;
            knock = Vector3.zero;
        }

        void ResetToGround()
        {
            var p = transform.position;
            Teleport(new Vector3(p.x, 0f, p.z) + Vector3.up * 2f, transform.rotation);
            vy = 0f;
        }

        public void FaceTowards(Vector3 p, float t)
        {
            Vector3 to = (p - transform.position).Flat();
            if (to.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Mathf.Clamp01(t * 15f));
        }

        public Fighter NearestEnemy(float range)
        {
            Fighter best = null;
            float bd = range * range;
            for (int i = 0; i < All.Count; i++)
            {
                var e = All[i];
                if (!IsEnemy(e) || e.Dead) continue;
                float d = (e.transform.position - transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        public Fighter FindTarget(float range)
        {
            if (lockTarget != null && !lockTarget.Dead &&
                Vector3.Distance(lockTarget.transform.position, transform.position) < range * 1.5f)
                return lockTarget;

            Vector3 aim = aimDir.Flat();
            if (aim.sqrMagnitude < 0.01f) aim = transform.forward;
            Fighter best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < All.Count; i++)
            {
                var e = All[i];
                if (!IsEnemy(e) || e.Dead) continue;
                Vector3 to = (e.transform.position - transform.position).Flat();
                float d = to.magnitude;
                if (d > range) continue;
                float ang = Vector3.Angle(aim, to);
                if (ang > 60f && d > 6f) continue;
                float score = d * (1f + ang / 45f);
                if (score < bestScore) { bestScore = score; best = e; }
            }
            return best;
        }
    }
}
