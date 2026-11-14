using System.Collections.Generic;
using UnityEngine;

namespace Naruthur
{
    public static class JutsuSystem
    {
        public static void Execute(Fighter f, Jutsu j, Fighter target)
        {
            if (f == null || f.Dead) return;
            Vector3 origin = f.transform.position + Vector3.up * 1.3f + f.transform.forward * 0.9f;
            Vector3 aim = AimDir(f, target, origin);

            switch (j.kind)
            {
                case JutsuKind.Projectile:
                    Projectile.Fire(f, j, origin, aim, target);
                    break;

                case JutsuKind.Spread:
                    for (int i = 0; i < j.count; i++)
                    {
                        float a = j.count == 1 ? 0f : Mathf.Lerp(-18f, 18f, i / (float)(j.count - 1));
                        Projectile.Fire(f, j, origin, Quaternion.AngleAxis(a, Vector3.up) * aim, target);
                    }
                    break;

                case JutsuKind.Dash:
                    f.StartJutsuDash(j, target);
                    break;

                case JutsuKind.SelfAoE:
                    if (j.spin) f.StartSpin(0.6f);
                    AoE(f, f.team, f.transform.position, j.radius, j.damage * f.DmgMult, 13f, j.launch ? 11f : 6f, 0.7f, null);
                    Fx.Ring(f.transform.position + Vector3.up * 0.2f, j.color, j.radius);
                    Fx.Burst(f.transform.position + Vector3.up * 0.5f, j.color, j.radius * 0.5f, 10);
                    Sfx.Play(Sfx.boom, f.transform.position, 0.9f);
                    GameManager.Instance?.CamShake(0.35f);
                    break;

                case JutsuKind.TargetAoE:
                    Vector3 p = target ? target.transform.position : f.transform.position + f.transform.forward * Mathf.Min(12f, j.range);
                    TargetStrike.Create(f, j, target, p);
                    break;

                case JutsuKind.Heal:
                    f.Heal(j.damage);
                    for (int i = 0; i < 12; i++)
                    {
                        Vector3 o = Random.insideUnitSphere * 0.8f; o.y = Random.Range(0f, 1.5f);
                        Fx.Sphere(f.transform.position + o, j.color, 0.3f, 0.05f, 0.9f, 2f, Vector3.up * 2f);
                    }
                    Fx.Ring(f.transform.position + Vector3.up * 0.2f, j.color, 2.5f);
                    break;

                case JutsuKind.Buff:
                    f.ApplyBuff(j);
                    Sfx.Play(Sfx.charge, f.transform.position);
                    break;

                case JutsuKind.Clones:
                    SpawnClones(f, j, target);
                    break;

                case JutsuKind.Teleport:
                    TeleportStrike(f, j, target);
                    break;

                case JutsuKind.Wave:
                    WaveObj.Create(f, j, aim.Flat().normalized);
                    break;
            }
        }

        static Vector3 AimDir(Fighter f, Fighter t, Vector3 origin)
        {
            if (t) return (t.Center - origin).normalized;
            Vector3 a = f.aimDir.Flat();
            if (a.sqrMagnitude < 0.01f) a = f.transform.forward;
            return a.normalized;
        }

        public static void AoE(Fighter src, int team, Vector3 center, float radius, float dmg, float knock, float up, float stun, Fighter exclude)
        {
            var list = Fighter.All;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e == null || e.Dead || e.team == team || e == exclude) continue;
                Vector3 to = e.transform.position - center;
                if (Mathf.Abs(to.y) > 3.5f) continue;
                to.y = 0f;
                float d = to.magnitude;
                if (d > radius + 0.4f) continue;
                Vector3 dir = d > 0.05f ? to / d : (src ? src.transform.forward : Vector3.forward);
                float fall = Mathf.Lerp(1f, 0.6f, d / Mathf.Max(0.1f, radius));
                Vector3 kv = dir * knock;
                kv.y = up;
                e.TakeDamage(dmg * fall, src, kv, stun);
            }
        }

        static void SpawnClones(Fighter f, Jutsu j, Fighter target)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            int existing = 0;
            foreach (var o in Fighter.All) if (o.isClone && o.summoner == f && !o.Dead) existing++;
            int n = Mathf.Min(j.count, 3 - existing);
            for (int i = 0; i < n; i++)
            {
                float side = (i % 2 == 0 ? 1f : -1f) * (1.6f + i * 0.6f);
                Vector3 pos = f.transform.position + f.transform.right * side - f.transform.forward * 0.5f;
                var c = gm.SpawnFighter(f.def, pos, f.transform.eulerAngles.y, f.team, false, true);
                c.summoner = f;
                c.lifeTime = j.duration;
                c.outScale = f.outScale;
                var ai = c.GetComponent<AIController>();
                if (ai)
                {
                    ai.followLeader = f;
                    ai.target = target;
                    ai.leash = 1e6f;
                    ai.aggroRange = 30f;
                }
                Fx.Poof(c.Center, 1.5f);
            }
            Sfx.Play(Sfx.poof, f.transform.position);
        }

        static void TeleportStrike(Fighter f, Jutsu j, Fighter target)
        {
            Fx.Poof(f.Center, 1.3f);
            for (int i = 0; i < 8; i++)
            {
                Vector3 v = Random.insideUnitSphere * 6f; v.y = Mathf.Abs(v.y) + 2f;
                Fx.Sphere(f.Center, j.color, 0.35f, 0.2f, 0.7f, 0f, v);
            }
            Sfx.Play(Sfx.poof, f.transform.position);
            if (target == null || target.Dead)
            {
                f.Teleport(f.transform.position + f.transform.forward * 8f, f.transform.rotation);
                Fx.Poof(f.Center, 1.2f);
                return;
            }
            Vector3 behind = target.transform.position - target.transform.forward * 1.6f;
            Quaternion rot = Quaternion.LookRotation((target.transform.position - behind).Flat().normalized + Vector3.forward * 0.0001f);
            f.Teleport(behind, rot);
            Fx.Poof(f.Center, 1.2f);
            Vector3 kv = f.transform.forward * 10f; kv.y = 5f;
            target.TakeDamage(j.damage * f.DmgMult, f, kv, 0.8f, true);
            Fx.Burst(target.Center, new Color(0.9f, 0.9f, 1f), 1.5f, 5);
            f.Attack();
        }
    }

    public class Fx : MonoBehaviour
    {
        float t, life, gravity;
        Vector3 s0, s1, vel;
        bool spin;

        public static GameObject Create(PrimitiveType type, Vector3 pos, Quaternion rot, Vector3 s0, Vector3 s1, Color c, float life, float emission = 2f, Vector3 vel = default, float gravity = 0f)
        {
            var go = Shapes.Make(type, GameManager.Dyn, pos, s0, c, false, rot, 0.3f, emission);
            Shapes.NoShadow(go);
            var fx = go.AddComponent<Fx>();
            fx.life = Mathf.Max(0.01f, life);
            fx.s0 = s0;
            fx.s1 = s1;
            fx.vel = vel;
            fx.gravity = gravity;
            return go;
        }

        public static GameObject Sphere(Vector3 pos, Color c, float size0, float size1, float life, float emission = 2f, Vector3 vel = default)
            => Create(PrimitiveType.Sphere, pos, Quaternion.identity, Vector3.one * size0, Vector3.one * size1, c, life, emission, vel);

        public static GameObject Attached(Transform parent, Color c, float size)
        {
            var go = Shapes.Make(PrimitiveType.Sphere, parent, Vector3.zero, Vector3.one * size, c, false, null, 0.5f, 3f);
            Shapes.NoShadow(go);
            go.AddComponent<Fx>().spin = true;
            go.GetComponent<Fx>().life = 999f;
            go.GetComponent<Fx>().s0 = go.GetComponent<Fx>().s1 = Vector3.one * size;
            return go;
        }

        public static void Burst(Vector3 pos, Color c, float radius, int debris = 8)
        {
            Create(PrimitiveType.Sphere, pos, Quaternion.identity, Vector3.one * 0.3f, Vector3.one * radius * 2f, c, 0.4f, 2.5f);
            Create(PrimitiveType.Sphere, pos, Quaternion.identity, Vector3.one * 0.2f, Vector3.one * radius * 1.2f, Color.white, 0.25f, 3f);
            for (int i = 0; i < debris; i++)
            {
                Vector3 v = Random.onUnitSphere * Random.Range(4f, 10f) * Mathf.Max(0.6f, radius * 0.4f);
                v.y = Mathf.Abs(v.y);
                Create(PrimitiveType.Cube, pos, Random.rotation, Vector3.one * 0.25f, Vector3.one * 0.1f, c, 0.6f, 2f, v, 18f);
            }
        }

        public static void Poof(Vector3 pos, float scale = 1f)
        {
            for (int i = 0; i < 7; i++)
            {
                Vector3 o = Random.insideUnitSphere * 0.5f * scale;
                Vector3 v = o.normalized * 1.5f + Vector3.up * 0.8f;
                float g = Random.Range(0.85f, 1f);
                Create(PrimitiveType.Sphere, pos + o, Quaternion.identity, Vector3.one * 0.4f * scale, Vector3.one * 1.3f * scale,
                    new Color(g, g, g), 0.45f, 0.4f, v);
            }
        }

        public static void Spark(Vector3 pos, Color c)
        {
            Create(PrimitiveType.Sphere, pos, Quaternion.identity, Vector3.one * 0.2f, Vector3.one * 0.9f, c, 0.15f, 3f);
            for (int i = 0; i < 4; i++)
                Create(PrimitiveType.Cube, pos, Random.rotation, Vector3.one * 0.12f, Vector3.one * 0.03f, c, 0.3f, 3f, Random.onUnitSphere * 6f, 10f);
        }

        public static void Ring(Vector3 pos, Color c, float radius)
        {
            Create(PrimitiveType.Cylinder, pos, Quaternion.identity, new Vector3(0.5f, 0.04f, 0.5f), new Vector3(radius * 2f, 0.04f, radius * 2f), c, 0.45f, 2.5f);
        }

        public static void Pillar(Vector3 pos, Color c, float radius, float height, float emission = 1.5f)
        {
            Create(PrimitiveType.Cylinder, pos + Vector3.up * height * 0.5f, Quaternion.identity,
                new Vector3(radius * 2f, 0.1f, radius * 2f), new Vector3(radius * 1.6f, height * 0.5f, radius * 1.6f), c, 0.8f, emission);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (spin) { transform.Rotate(0f, 720f * dt, 300f * dt, Space.Self); return; }
            t += dt;
            float k = Mathf.Clamp01(t / life);
            float e = 1f - (1f - k) * (1f - k);
            Vector3 s = Vector3.LerpUnclamped(s0, s1, e);
            if (k > 0.7f) s *= 1f - (k - 0.7f) / 0.3f;
            transform.localScale = s;
            vel.y -= gravity * dt;
            transform.position += vel * dt;
            if (t >= life) Destroy(gameObject);
        }
    }

    public class Projectile : MonoBehaviour
    {
        Jutsu j;
        Fighter owner, target;
        int team;
        Vector3 dir;
        float speed, size, dmg, life = 3.2f, trailT;
        Transform disc;

        public static void Fire(Fighter owner, Jutsu j, Vector3 origin, Vector3 dir, Fighter target)
        {
            var go = Shapes.Make(PrimitiveType.Sphere, GameManager.Dyn, origin, Vector3.one * j.size, j.color, false, null, 0.5f, 2.5f);
            Shapes.NoShadow(go);
            var p = go.AddComponent<Projectile>();
            p.j = j;
            p.owner = owner;
            p.team = owner.team;
            p.target = target;
            p.dir = dir.normalized;
            p.speed = j.speed;
            p.size = j.size;
            p.dmg = j.damage * owner.DmgMult;
            p.life = Mathf.Max(0.6f, j.range / Mathf.Max(1f, j.speed) + 0.6f);
            if (j.name == "Rasenshuriken")
            {
                var d = Shapes.Make(PrimitiveType.Cylinder, go.transform, Vector3.zero, new Vector3(2.6f, 0.03f, 2.6f), Color.white, false, null, 0.5f, 2f);
                Shapes.NoShadow(d);
                p.disc = d.transform;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            life -= dt;
            Vector3 pos = transform.position;

            if (target != null && !target.Dead)
            {
                Vector3 want = (target.Center - pos).normalized;
                dir = Vector3.RotateTowards(dir, want, 35f * Mathf.Deg2Rad * dt, 0f);
            }

            Vector3 step = dir * speed * dt;
            var list = Fighter.All;
            for (int i = 0; i < list.Count; i++)
            {
                var f = list[i];
                if (f == null || f.Dead || f.team == team) continue;
                if (SegDist(f.Center, pos, pos + step) < size * 0.5f + 0.65f)
                {
                    transform.position = f.Center - dir * 0.3f;
                    Hit(f);
                    return;
                }
            }

            if (Physics.Raycast(pos, dir, out var hit, step.magnitude + size * 0.3f, ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponent<CharacterController>() == null)
            {
                transform.position = hit.point;
                Hit(null);
                return;
            }

            transform.position = pos + step;
            if (disc) disc.Rotate(0f, 1500f * dt, 0f, Space.Self);

            trailT -= dt;
            if (trailT <= 0f)
            {
                trailT = 0.035f;
                Fx.Sphere(pos, j.color, size * 0.7f, 0.05f, 0.3f, 2f);
            }

            if (life <= 0f) Hit(null);
        }

        void Hit(Fighter direct)
        {
            Vector3 p = transform.position;
            Fighter src = owner != null ? owner : null;
            if (direct != null)
            {
                Vector3 kv = dir.Flat().normalized * (j.radius > 0f ? 10f : 3f);
                kv.y = j.radius > 3f ? 6f : 0f;
                direct.TakeDamage(dmg, src, kv, j.radius > 3f ? 0.6f : 0.25f);
            }
            if (j.radius > 0.5f)
            {
                JutsuSystem.AoE(src, team, p, j.radius, dmg * 0.6f, 11f, 6f, 0.5f, direct);
                Fx.Burst(p, j.color, j.radius * 0.55f, j.radius > 3f ? 10 : 4);
                Sfx.Play(Sfx.boom, p, j.radius > 3f ? 1f : 0.5f);
                if (j.radius > 3f) GameManager.Instance?.CamShake(0.3f);
            }
            else
            {
                Fx.Spark(p, j.color);
            }
            Destroy(gameObject);
        }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }
    }

    /// <summary>Delayed strike at a target's feet (Sand Coffin, Amaterasu, Water Prison, Earth Spikes).</summary>
    public class TargetStrike : MonoBehaviour
    {
        Fighter owner, target;
        Jutsu j;
        int team;
        float t, dmgMult;
        const float Delay = 0.75f;

        public static void Create(Fighter owner, Jutsu j, Fighter target, Vector3 pos)
        {
            var c = j.color * 0.7f; c.a = 1f;
            var go = Shapes.Make(PrimitiveType.Cylinder, GameManager.Dyn, pos + Vector3.up * 0.1f, new Vector3(j.radius * 2f, 0.03f, j.radius * 2f), c, false, null, 0.1f, 0.8f);
            Shapes.NoShadow(go);
            var s = go.AddComponent<TargetStrike>();
            s.owner = owner;
            s.team = owner.team;
            s.j = j;
            s.target = target;
            s.dmgMult = owner.DmgMult;
        }

        void Update()
        {
            t += Time.deltaTime;
            if (t < Delay * 0.6f && target != null && !target.Dead)
                transform.position = target.transform.position + Vector3.up * 0.1f;
            float pulse = 1f + Mathf.Sin(t * 30f) * 0.08f;
            transform.localScale = new Vector3(j.radius * 2f * pulse, 0.03f, j.radius * 2f * pulse);
            if (t < Delay) return;

            Vector3 p = transform.position;
            Fx.Pillar(p, j.color, j.radius, j.burn ? 3.5f : 5f, j.burn ? 0f : 1.5f);
            Fx.Burst(p + Vector3.up, j.color, j.radius * 0.6f, 8);
            Sfx.Play(Sfx.boom, p, 0.8f);

            Fighter src = owner != null ? owner : null;
            var list = Fighter.All;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e == null || e.Dead || e.team == team) continue;
                Vector3 to = e.transform.position - p;
                if (Mathf.Abs(to.y) > 4f || to.Flat().magnitude > j.radius + 0.5f) continue;
                Vector3 kv = j.launch ? Vector3.up * 9f : Vector3.zero;
                e.TakeDamage(j.damage * dmgMult, src, kv, j.stun ? 0.3f : 0.4f, true);
                if (j.stun) e.Stun(1.5f);
                if (j.burn) e.ApplyBurn(j.damage * 0.4f, 5f, src);
            }
            Destroy(gameObject);
        }
    }

    /// <summary>A travelling wall of sand / wind that hits everything it passes through once.</summary>
    public class WaveObj : MonoBehaviour
    {
        Fighter owner;
        Jutsu j;
        int team;
        Vector3 dir;
        float traveled, dmgMult, fxT;
        readonly HashSet<Fighter> hit = new HashSet<Fighter>();

        public static void Create(Fighter owner, Jutsu j, Vector3 dir)
        {
            if (dir.sqrMagnitude < 0.01f) dir = owner.transform.forward;
            var pos = owner.transform.position + dir * 2f + Vector3.up * 1.5f;
            var go = Shapes.Make(PrimitiveType.Cube, GameManager.Dyn, pos, new Vector3(j.size, 3.2f, 1.6f), j.color, false, Quaternion.LookRotation(dir), 0.1f, 0.6f);
            Shapes.NoShadow(go);
            var w = go.AddComponent<WaveObj>();
            w.owner = owner;
            w.team = owner.team;
            w.j = j;
            w.dir = dir;
            w.dmgMult = owner.DmgMult;
            Sfx.Play(Sfx.boom, pos, 0.6f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float step = j.speed * dt;
            traveled += step;
            Vector3 p = transform.position + dir * step;
            var gm = GameManager.Instance;
            if (gm != null && gm.world != null)
                p.y = Mathf.Max(gm.world.Ground(p.x, p.z), gm.world.water) + 1.5f;
            transform.position = p;

            fxT -= dt;
            if (fxT <= 0f)
            {
                fxT = 0.05f;
                Vector3 o = transform.right * Random.Range(-j.size * 0.5f, j.size * 0.5f) + Vector3.up * Random.Range(-1f, 1.5f);
                Fx.Create(PrimitiveType.Cube, p + o, Random.rotation, Vector3.one * 0.5f, Vector3.one * 0.1f, j.color, 0.5f, 0.5f, Vector3.up * 3f + dir * 4f, 8f);
            }

            Fighter src = owner != null ? owner : null;
            var list = Fighter.All;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e == null || e.Dead || e.team == team || hit.Contains(e)) continue;
                Vector3 local = transform.InverseTransformPoint(e.Center);
                if (Mathf.Abs(local.x) < 0.5f + 0.5f / j.size && Mathf.Abs(local.z) < 1f && Mathf.Abs(local.y) < 0.7f)
                {
                    hit.Add(e);
                    Vector3 kv = dir * 14f; kv.y = 6f;
                    e.TakeDamage(j.damage * dmgMult, src, kv, 0.7f);
                }
            }

            if (traveled >= j.range)
            {
                Fx.Burst(p, j.color, j.size * 0.3f, 6);
                Destroy(gameObject);
            }
        }
    }
}
