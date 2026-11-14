using UnityEngine;
using UnityEngine.InputSystem;

namespace Naruthur
{
    public class PlayerController : MonoBehaviour
    {
        public Fighter me;
        public ThirdPersonCamera cam;

        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var gm = GameManager.Instance;
            if (me == null || kb == null || gm == null) return;

            if (me.Dead || !gm.ControlsEnabled)
            {
                me.moveInput = Vector3.zero;
                me.blockInput = me.chargeInput = me.sprintInput = false;
                return;
            }

            Vector2 mv = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) mv.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) mv.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) mv.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) mv.x -= 1f;

            Vector3 fwd = cam.transform.forward.Flat().normalized;
            Vector3 right = cam.transform.right.Flat().normalized;
            Vector3 move = Vector3.ClampMagnitude(fwd * mv.y + right * mv.x, 1f);

            me.moveInput = move;
            me.sprintInput = kb.leftShiftKey.isPressed;
            bool lmb = mouse != null && mouse.leftButton.isPressed;
            bool rmb = mouse != null && mouse.rightButton.isPressed;
            me.blockInput = rmb || kb.kKey.isPressed;
            me.chargeInput = kb.cKey.isPressed;
            me.aimDir = cam.transform.forward;

            if (kb.spaceKey.wasPressedThisFrame) me.Jump();
            if (lmb || kb.jKey.isPressed) me.Attack();
            if (kb.qKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame) me.Dodge(move);
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) me.CastJutsu(0);
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) me.CastJutsu(1);
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) me.CastJutsu(2);

            if (kb.tabKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame || (mouse != null && mouse.middleButton.wasPressedThisFrame))
                ToggleLock();

            if (me.lockTarget != null && (me.lockTarget.Dead || Vector3.Distance(me.lockTarget.transform.position, transform.position) > 45f))
                me.lockTarget = null;
            cam.lockOn = me.lockTarget;
        }

        void ToggleLock()
        {
            if (me.lockTarget != null) { me.lockTarget = null; return; }
            Fighter best = null;
            float bestScore = float.MaxValue;
            Vector3 camFwd = cam.transform.forward.Flat().normalized;
            foreach (var e in Fighter.All)
            {
                if (!me.IsEnemy(e) || e.Dead) continue;
                Vector3 to = (e.transform.position - transform.position).Flat();
                float d = to.magnitude;
                if (d > 40f) continue;
                float ang = Vector3.Angle(camFwd, to);
                float score = d + ang * 0.4f;
                if (score < bestScore) { bestScore = score; best = e; }
            }
            me.lockTarget = best;
        }
    }

    public class AIController : MonoBehaviour
    {
        public Fighter me;
        public Fighter target;
        public Fighter followLeader;
        public Vector3 home;
        public float leash = 45f, aggroRange = 22f;
        public bool unlimited;
        public int difficulty = 1;

        float think, retarget, blockT, chargeT, attackGap, strafeT, stuckT, wanderT;
        int comboCount;
        Vector3 strafeDir, wanderPoint;
        bool returning;

        float Reaction => difficulty == 0 ? 0.7f : difficulty == 1 ? 0.4f : 0.2f;
        float BlockChance => difficulty == 0 ? 0.1f : difficulty == 1 ? 0.3f : 0.5f;
        float DodgeChance => difficulty == 0 ? 0.05f : difficulty == 1 ? 0.12f : 0.22f;
        float JutsuChance => difficulty == 0 ? 0.15f : difficulty == 1 ? 0.3f : 0.45f;
        float AttackInterval => difficulty == 0 ? 0.55f : difficulty == 1 ? 0.36f : 0.26f;

        public void OnHurt(Fighter src)
        {
            if (src != null && !src.Dead && me.IsEnemy(src) && (target == null || Random.value < 0.3f))
            {
                target = src;
                returning = false;
            }
        }

        void Update()
        {
            if (me == null || me.Dead) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var gm = GameManager.Instance;

            me.moveInput = Vector3.zero;
            me.sprintInput = false;
            blockT -= dt;
            chargeT -= dt;
            me.blockInput = blockT > 0f;
            me.chargeInput = chargeT > 0f;

            if (gm == null || !gm.CombatActive)
            {
                me.blockInput = me.chargeInput = false;
                return;
            }

            if (target != null && (target.Dead || !target.isActiveAndEnabled)) target = null;
            retarget -= dt;
            if (target == null || retarget <= 0f)
            {
                retarget = 1f;
                var nt = FindEnemy();
                if (nt != null && (target == null || Dist(nt) < Dist(target) - 4f)) target = nt;
            }

            if (!unlimited && followLeader == null && (me.transform.position - home).Flat().magnitude > leash)
            {
                returning = true;
                target = null;
            }

            if (returning)
            {
                MoveTo(home, true, dt);
                if ((me.transform.position - home).Flat().magnitude < 5f)
                {
                    returning = false;
                    me.Heal(me.maxHp);
                }
                return;
            }

            if (target == null)
            {
                me.lockTarget = null;
                if (followLeader != null && !followLeader.Dead)
                {
                    float d = (followLeader.transform.position - me.transform.position).Flat().magnitude;
                    if (d > 4f) MoveTo(followLeader.transform.position, d > 10f, dt);
                }
                else Wander(dt);
                return;
            }

            me.lockTarget = target;
            Vector3 to = (target.transform.position - me.transform.position).Flat();
            float dist = to.magnitude;
            Vector3 dir = dist > 0.01f ? to / dist : me.transform.forward;
            me.aimDir = dir;

            if (chargeT > 0f)
            {
                if (dist < 7f) { chargeT = 0f; me.chargeInput = false; }
                else return;
            }

            think -= dt;
            if (think <= 0f)
            {
                think = Reaction * Random.Range(0.8f, 1.2f);
                Decide(dist, dir);
            }

            if (blockT > 0f) return;

            const float desired = 1.8f;
            if (dist > desired + 0.4f)
            {
                MoveDir(dir, dist > 9f, dt);
            }
            else
            {
                strafeT -= dt;
                if (strafeT <= 0f)
                {
                    strafeT = Random.Range(0.8f, 2f);
                    strafeDir = Vector3.Cross(Vector3.up, dir) * (Random.value < 0.5f ? 1f : -1f);
                }
                me.moveInput = strafeDir * 0.35f;
                me.FaceTowards(target.transform.position, dt);
                attackGap -= dt;
                if (attackGap <= 0f)
                {
                    me.Attack();
                    attackGap = AttackInterval;
                    comboCount++;
                    if (comboCount >= 3)
                    {
                        comboCount = 0;
                        attackGap += Random.Range(0.5f, 1.2f) * (difficulty == 2 ? 0.6f : 1f);
                    }
                }
            }
        }

        void Decide(float dist, Vector3 dir)
        {
            float r = Random.value;
            if (target.IsAttacking && dist < 3.5f)
            {
                if (r < BlockChance) { blockT = 0.5f; return; }
                if (r < BlockChance + DodgeChance)
                {
                    me.Dodge(Vector3.Cross(Vector3.up, dir) * (Random.value < 0.5f ? 1f : -1f) - dir * 0.5f);
                    return;
                }
            }

            if (me.chakra < 20f && dist > 12f && Random.value < 0.6f)
            {
                chargeT = 1.5f;
                return;
            }

            if (Random.value < JutsuChance && me.def.jutsus.Length > 0)
            {
                int start = Random.Range(0, me.def.jutsus.Length);
                for (int k = 0; k < me.def.jutsus.Length; k++)
                {
                    int i = (start + k) % me.def.jutsus.Length;
                    if (Suitable(me.def.jutsus[i], dist) && me.CastJutsu(i)) return;
                }
            }

            if (dist > 6f && Random.value < 0.08f) me.Jump();
        }

        bool Suitable(Jutsu j, float dist)
        {
            switch (j.kind)
            {
                case JutsuKind.Projectile:
                case JutsuKind.Spread:
                case JutsuKind.Wave: return dist > 4f && dist < j.range;
                case JutsuKind.Dash: return dist > 4f && dist < j.range;
                case JutsuKind.SelfAoE: return dist < j.radius;
                case JutsuKind.TargetAoE: return dist < j.range;
                case JutsuKind.Heal: return me.hp < me.maxHp * 0.45f;
                case JutsuKind.Buff: return dist < 12f;
                case JutsuKind.Clones: return !me.isClone && dist < 25f;
                case JutsuKind.Teleport: return dist > 5f && dist < j.range;
            }
            return false;
        }

        Fighter FindEnemy()
        {
            float range = unlimited ? 9999f : aggroRange;
            Fighter best = null;
            float bd = range;
            foreach (var e in Fighter.All)
            {
                if (!me.IsEnemy(e) || e.Dead) continue;
                float d = Dist(e);
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        float Dist(Fighter f) => Vector3.Distance(f.transform.position, me.transform.position);

        void Wander(float dt)
        {
            wanderT -= dt;
            if (wanderT <= 0f)
            {
                wanderT = Random.Range(4f, 8f);
                Vector2 c = Random.insideUnitCircle * 12f;
                wanderPoint = home + new Vector3(c.x, 0f, c.y);
            }
            if ((wanderPoint - me.transform.position).Flat().magnitude > 1.5f)
                MoveTo(wanderPoint, false, dt, 0.4f);
        }

        void MoveTo(Vector3 p, bool sprint, float dt, float speed = 1f)
        {
            Vector3 to = (p - me.transform.position).Flat();
            if (to.sqrMagnitude < 0.01f) return;
            MoveDir(to.normalized * speed, sprint, dt);
        }

        void MoveDir(Vector3 dir, bool sprint, float dt)
        {
            me.moveInput = dir;
            me.sprintInput = sprint;
            // Jump over obstacles when progress stalls.
            if (me.Grounded && me.Velocity.sqrMagnitude > 1f)
            {
                float actual = me.GetComponent<CharacterController>().velocity.Flat().magnitude;
                if (actual < me.Velocity.magnitude * 0.3f) stuckT += dt; else stuckT = 0f;
                if (stuckT > 0.35f) { stuckT = 0f; me.Jump(); }
            }
        }
    }

    public class ThirdPersonCamera : MonoBehaviour
    {
        public Transform target;
        public Fighter lockOn;
        public float yaw, pitch = 15f, distance = 7f;
        float curDist = 7f, shake;
        readonly RaycastHit[] hits = new RaycastHit[16];

        public void Shake(float amt) => shake = Mathf.Max(shake, amt);

        public void SnapBehind()
        {
            if (target == null) return;
            yaw = target.eulerAngles.y;
            pitch = 15f;
            curDist = distance;
            LateUpdate();
        }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.unscaledDeltaTime;
            var gm = GameManager.Instance;
            var mouse = Mouse.current;

            if (gm != null && gm.CursorLocked && mouse != null)
            {
                Vector2 d = mouse.delta.ReadValue();
                yaw += d.x * 0.12f;
                pitch = Mathf.Clamp(pitch - d.y * 0.12f, -25f, 70f);
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * 0.8f, 3f, 16f);
            }

            if (lockOn != null && !lockOn.Dead)
            {
                Vector3 to = (lockOn.transform.position - target.position).Flat();
                if (to.sqrMagnitude > 1f)
                {
                    float want = Quaternion.LookRotation(to).eulerAngles.y;
                    yaw = Mathf.LerpAngle(yaw, want, 1f - Mathf.Exp(-6f * dt));
                }
            }

            Vector3 pivot = target.position + Vector3.up * 1.7f;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rot * Vector3.back;

            float want2 = distance;
            int n = Physics.SphereCastNonAlloc(pivot, 0.3f, back, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider is CharacterController) continue;
                if (hits[i].distance > 0f) want2 = Mathf.Min(want2, hits[i].distance);
            }
            curDist = want2 < curDist ? want2 : Mathf.Lerp(curDist, want2, 1f - Mathf.Exp(-4f * dt));

            Vector3 pos = pivot + back * curDist;
            if (gm != null && gm.world != null)
                pos.y = Mathf.Max(pos.y, gm.world.Ground(pos.x, pos.z) + 0.4f);

            if (shake > 0f)
            {
                pos += Random.insideUnitSphere * shake * 0.5f;
                shake = Mathf.MoveTowards(shake, 0f, dt * 2.5f);
            }

            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(pivot - pos);
        }
    }

    public class Villager : MonoBehaviour
    {
        CharacterController cc;
        NinjaAnimator anim;
        Vector3 home, target;
        float radius, waitT, stuckT, vy, speed;

        public void Init(CharacterDef d, Vector3 home, float radius)
        {
            cc = gameObject.AddComponent<CharacterController>();
            cc.height = 2f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0, 1f, 0);
            cc.stepOffset = 0.45f;
            anim = NinjaBuilder.Build(transform, d);
            this.home = home;
            this.radius = radius;
            speed = Random.Range(1.6f, 2.6f);
            waitT = Random.Range(0f, 4f);
            Pick();
        }

        void Pick()
        {
            Vector2 c = Random.insideUnitCircle * radius;
            target = home + new Vector3(c.x, 0f, c.y);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var cam = Camera.main;
            if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > 160f * 160f) return;

            Vector3 move = Vector3.zero;
            if (waitT > 0f) waitT -= dt;
            else
            {
                Vector3 to = (target - transform.position).Flat();
                if (to.magnitude < 1f) { waitT = Random.Range(2f, 6f); Pick(); }
                else
                {
                    move = to.normalized * speed;
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 360f * dt);
                }
            }

            if (cc.isGrounded && vy < 0f) vy = -2f;
            vy -= 30f * dt;
            cc.Move((move + Vector3.up * vy) * dt);

            if (move.sqrMagnitude > 0.1f && cc.velocity.Flat().magnitude < speed * 0.3f)
            {
                stuckT += dt;
                if (stuckT > 1f) { stuckT = 0f; Pick(); }
            }
            else stuckT = 0f;

            anim.speed01 = move.sqrMagnitude > 0.1f ? 0.3f : 0f;
            anim.grounded = true;
        }
    }
}
