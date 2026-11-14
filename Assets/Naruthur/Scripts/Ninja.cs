using UnityEngine;

namespace Naruthur
{
    /// <summary>Procedural pose animation for the blocky ninja rig. Owners write the state fields each frame.</summary>
    public class NinjaAnimator : MonoBehaviour
    {
        public Transform visual, hips, torso, head, armL, armR, legL, legR, handR;

        [HideInInspector] public float speed01, vy, attackT = -1f, hitT, spinT;
        [HideInInspector] public int attackStep;
        [HideInInspector] public bool sprinting, grounded = true, casting, blocking, dead, charging;

        float phase, castPhase, deadBlend, spinAngle;
        const float HipsBase = 0.95f;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float tm = Time.time;

            Vector3 aR = new Vector3(0, 0, 6), aL = new Vector3(0, 0, -6);
            Vector3 lR = Vector3.zero, lL = Vector3.zero, tor = Vector3.zero, hd = Vector3.zero;
            float hy = HipsBase + Mathf.Sin(tm * 2.2f) * 0.012f;
            float rate = 14f;

            if (dead)
            {
                deadBlend = Mathf.MoveTowards(deadBlend, 1f, dt * 2.5f);
                aR = new Vector3(-10, 0, 70); aL = new Vector3(-10, 0, -70);
                lR = new Vector3(0, 0, 8); lL = new Vector3(0, 0, -8);
            }
            else
            {
                deadBlend = Mathf.MoveTowards(deadBlend, 0f, dt * 4f);

                if (grounded && speed01 > 0.05f)
                {
                    phase += dt * Mathf.Lerp(5f, 13f, speed01);
                    float s = Mathf.Sin(phase);
                    lR.x = s * 50f * speed01;
                    lL.x = -s * 50f * speed01;
                    if (sprinting)
                    {
                        // The classic ninja run: arms swept back, body leaning in.
                        aR = new Vector3(80, 0, 8); aL = new Vector3(80, 0, -8);
                        tor.x = 30f; hd.x = -20f;
                    }
                    else
                    {
                        aR.x = -s * 45f * speed01; aL.x = s * 45f * speed01;
                        tor.x = 6f * speed01;
                    }
                    hy += Mathf.Abs(Mathf.Cos(phase)) * 0.07f * speed01 - 0.03f * speed01;
                }

                if (!grounded)
                {
                    lR.x = -55f; lL.x = vy > 0 ? 25f : -10f;
                    aR = new Vector3(-20, 0, 55); aL = new Vector3(-20, 0, -55);
                }

                if (charging)
                {
                    hy -= 0.18f;
                    lR.x = -35f; lL.x = -35f;
                    aR = new Vector3(15, 0, 30); aL = new Vector3(15, 0, -30);
                    tor.x = 12f;
                    tor.y = Mathf.Sin(tm * 40f) * 2f;
                }

                if (blocking)
                {
                    aR = new Vector3(-80, 0, -42); aL = new Vector3(-80, 0, 42);
                    tor.x = 10f;
                }

                if (casting)
                {
                    // Rapid hand signs.
                    castPhase += dt * 30f;
                    aR = new Vector3(-65 + Mathf.Sin(castPhase) * 10f, 0, -38);
                    aL = new Vector3(-65 + Mathf.Cos(castPhase) * 10f, 0, 38);
                    hd.x = 12f;
                }

                if (attackT >= 0f)
                {
                    rate = 40f;
                    float k = attackT < 0.35f ? attackT / 0.35f : 1f - (attackT - 0.35f) / 0.65f;
                    k = Mathf.Clamp01(k);
                    switch (attackStep)
                    {
                        case 0: aR = new Vector3(-95f * k, 0, 5); aL = new Vector3(-30, 0, -20); tor.y = -30f * k; break;
                        case 1: aL = new Vector3(-95f * k, 0, -5); aR = new Vector3(-30, 0, 20); tor.y = 30f * k; break;
                        case 2: lR.x = -100f * k; lL.x = 15f * k; tor.x = -18f * k; aR = new Vector3(30, 0, 40); aL = new Vector3(30, 0, -40); break;
                        default: aR = new Vector3(-90f, 0, 0); aL = new Vector3(30, 0, -20); tor.x = 25f; tor.y = -15f; break;
                    }
                }

                if (spinT > 0f)
                {
                    lR.x = -90f;
                    aR = new Vector3(0, 0, 80); aL = new Vector3(0, 0, -80);
                }

                if (hitT > 0f)
                {
                    tor.x = -28f * Mathf.Clamp01(hitT * 4f);
                    hd.x = -15f;
                    rate = 30f;
                }
            }

            float r = 1f - Mathf.Exp(-rate * dt);
            armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(aR), r);
            armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(aL), r);
            legR.localRotation = Quaternion.Slerp(legR.localRotation, Quaternion.Euler(lR), r);
            legL.localRotation = Quaternion.Slerp(legL.localRotation, Quaternion.Euler(lL), r);
            torso.localRotation = Quaternion.Slerp(torso.localRotation, Quaternion.Euler(tor), r);
            head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(hd), r);
            hips.localPosition = Vector3.Lerp(hips.localPosition, new Vector3(0, hy, 0), r);

            float db = deadBlend * deadBlend * (3f - 2f * deadBlend);
            Quaternion vis = Quaternion.Euler(-88f * db, 0, 0);
            if (spinT > 0f && !dead)
            {
                spinAngle += dt * 1300f;
                vis = Quaternion.Euler(0, spinAngle, 0);
            }
            else spinAngle = 0f;
            visual.localRotation = vis;
            visual.localPosition = new Vector3(0, 0.18f * db, 0);
        }
    }

    /// <summary>Builds a stylised character from primitives, including per-character hair and gear.</summary>
    public static class NinjaBuilder
    {
        static readonly Color Metal = new Color(0.75f, 0.77f, 0.8f);
        static readonly Color Black = new Color(0.05f, 0.05f, 0.06f);

        public static NinjaAnimator Build(Transform root, CharacterDef d)
        {
            var an = root.gameObject.AddComponent<NinjaAnimator>();
            var visual = Pivot("Visual", root, Vector3.zero);
            var hips = Pivot("Hips", visual, new Vector3(0, 0.95f, 0));
            var torso = Pivot("Torso", hips, Vector3.zero);
            var head = Pivot("Head", torso, new Vector3(0, 0.66f, 0));
            var armR = Pivot("ArmR", torso, new Vector3(0.36f, 0.58f, 0));
            var armL = Pivot("ArmL", torso, new Vector3(-0.36f, 0.58f, 0));
            var legR = Pivot("LegR", hips, new Vector3(0.14f, -0.05f, 0));
            var legL = Pivot("LegL", hips, new Vector3(-0.14f, -0.05f, 0));

            Color sleeve = d.sleeve.a > 0f ? d.sleeve : d.outfit;

            B(torso, new Vector3(0, 0.32f, 0), new Vector3(0.56f, 0.62f, 0.32f), d.outfit);
            B(hips, new Vector3(0, -0.02f, 0), new Vector3(0.5f, 0.18f, 0.3f), d.outfit2);
            B(torso, new Vector3(0, 0.66f, 0), new Vector3(0.16f, 0.12f, 0.16f), d.skin);
            B(head, new Vector3(0, 0.22f, 0), new Vector3(0.44f, 0.44f, 0.42f), d.skin);
            B(head, new Vector3(0.1f, 0.24f, 0.212f), new Vector3(0.07f, 0.08f, 0.02f), d.eyes);
            B(head, new Vector3(-0.1f, 0.24f, 0.212f), new Vector3(0.07f, 0.08f, 0.02f), d.eyes);

            foreach (var arm in new[] { armR, armL })
            {
                B(arm, new Vector3(0, -0.17f, 0), new Vector3(0.17f, 0.38f, 0.17f), sleeve);
                B(arm, new Vector3(0, -0.46f, 0), new Vector3(0.15f, 0.24f, 0.15f), d.skin);
                B(arm, new Vector3(0, -0.63f, 0), new Vector3(0.16f, 0.13f, 0.16f), d.skin);
            }
            var handR = Pivot("HandR", armR, new Vector3(0, -0.72f, 0.05f));

            foreach (var leg in new[] { legR, legL })
            {
                B(leg, new Vector3(0, -0.42f, 0), new Vector3(0.21f, 0.84f, 0.22f), d.outfit2);
                B(leg, new Vector3(0, -0.87f, 0.05f), new Vector3(0.2f, 0.08f, 0.3f), d.shoes);
            }

            Accessories(d, torso, head, hips, legR, legL);

            an.visual = visual; an.hips = hips; an.torso = torso; an.head = head;
            an.armR = armR; an.armL = armL; an.legR = legR; an.legL = legL; an.handR = handR;
            return an;
        }

        static void Accessories(CharacterDef d, Transform torso, Transform head, Transform hips, Transform legR, Transform legL)
        {
            switch (d.id)
            {
                case "naruto":
                    B(torso, new Vector3(0, 0.55f, 0), new Vector3(0.58f, 0.16f, 0.34f), Black);
                    Cap(head, d.hair);
                    for (int i = 0; i < 10; i++)
                    {
                        float a = i * 36f * Mathf.Deg2Rad;
                        Spike(head, d.hair, new Vector3(0, 0.42f, -0.02f), new Vector3(Mathf.Cos(a) * 0.9f, 0.75f, Mathf.Sin(a) * 0.9f), 0.3f, 0.13f);
                    }
                    Spike(head, d.hair, new Vector3(0, 0.44f, 0), new Vector3(0.2f, 1f, -0.3f), 0.3f, 0.14f);
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 0.12f + i * 0.035f;
                        B(head, new Vector3(0.15f, y, 0.212f), new Vector3(0.09f, 0.012f, 0.01f), Black);
                        B(head, new Vector3(-0.15f, y, 0.212f), new Vector3(0.09f, 0.012f, 0.01f), Black);
                    }
                    Band(head, d.band);
                    break;

                case "sasuke":
                    Cap(head, d.hair);
                    for (int i = 0; i < 6; i++)
                        Spike(head, d.hair, new Vector3(0, 0.36f, -0.1f), new Vector3(Mathf.Lerp(-0.7f, 0.7f, i / 5f), 0.55f, -1f), 0.34f, 0.14f);
                    B(head, new Vector3(0.2f, 0.2f, 0.17f), new Vector3(0.06f, 0.26f, 0.08f), d.hair);
                    B(head, new Vector3(-0.2f, 0.2f, 0.17f), new Vector3(0.06f, 0.26f, 0.08f), d.hair);
                    Band(head, d.band);
                    break;

                case "sakura":
                    Cap(head, d.hair);
                    B(head, new Vector3(0, 0.16f, -0.17f), new Vector3(0.48f, 0.44f, 0.14f), d.hair);
                    B(head, new Vector3(0.21f, 0.2f, 0.08f), new Vector3(0.06f, 0.3f, 0.22f), d.hair);
                    B(head, new Vector3(-0.21f, 0.2f, 0.08f), new Vector3(0.06f, 0.3f, 0.22f), d.hair);
                    Band(head, d.band, 0.38f);
                    break;

                case "kakashi":
                    B(torso, new Vector3(0, 0.33f, 0), new Vector3(0.6f, 0.5f, 0.36f), new Color(0.35f, 0.42f, 0.25f));
                    B(torso, new Vector3(0.15f, 0.36f, 0.19f), new Vector3(0.12f, 0.14f, 0.04f), new Color(0.3f, 0.36f, 0.22f));
                    B(torso, new Vector3(-0.15f, 0.36f, 0.19f), new Vector3(0.12f, 0.14f, 0.04f), new Color(0.3f, 0.36f, 0.22f));
                    Cap(head, d.hair);
                    Vector3[] dirs = { new Vector3(-0.5f, 1, -0.2f), new Vector3(-0.2f, 1, 0), new Vector3(-0.8f, 0.8f, -0.3f), new Vector3(0, 1, -0.4f), new Vector3(-0.4f, 0.9f, 0.25f), new Vector3(0.2f, 1f, -0.1f) };
                    foreach (var dir in dirs) Spike(head, d.hair, new Vector3(0, 0.42f, -0.02f), dir, 0.42f, 0.16f);
                    B(head, new Vector3(0, 0.1f, 0.005f), new Vector3(0.452f, 0.2f, 0.432f), d.outfit);
                    Band(head, d.band, 0.32f, 12f);
                    B(head, new Vector3(-0.1f, 0.25f, 0.215f), new Vector3(0.13f, 0.11f, 0.02f), d.band);
                    break;

                case "lee":
                    B(head, new Vector3(0, 0.4f, 0), new Vector3(0.48f, 0.16f, 0.48f), d.hair);
                    B(head, new Vector3(0, 0.27f, -0.05f), new Vector3(0.48f, 0.32f, 0.4f), d.hair);
                    B(head, new Vector3(0.1f, 0.31f, 0.213f), new Vector3(0.15f, 0.055f, 0.02f), Black);
                    B(head, new Vector3(-0.1f, 0.31f, 0.213f), new Vector3(0.15f, 0.055f, 0.02f), Black);
                    B(hips, new Vector3(0, 0.05f, 0), new Vector3(0.53f, 0.1f, 0.32f), d.band);
                    B(legR, new Vector3(0, -0.68f, 0), new Vector3(0.25f, 0.26f, 0.26f), d.shoes);
                    B(legL, new Vector3(0, -0.68f, 0), new Vector3(0.25f, 0.26f, 0.26f), d.shoes);
                    break;

                case "gaara":
                    Cap(head, d.hair);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 45f * Mathf.Deg2Rad;
                        Spike(head, d.hair, new Vector3(0, 0.4f, -0.02f), new Vector3(Mathf.Cos(a), 0.9f, Mathf.Sin(a)), 0.2f, 0.12f);
                    }
                    B(head, new Vector3(0.1f, 0.24f, 0.211f), new Vector3(0.11f, 0.11f, 0.01f), Black);
                    B(head, new Vector3(-0.1f, 0.24f, 0.211f), new Vector3(0.11f, 0.11f, 0.01f), Black);
                    B(head, new Vector3(0.1f, 0.24f, 0.214f), new Vector3(0.05f, 0.05f, 0.01f), d.eyes);
                    B(head, new Vector3(-0.1f, 0.24f, 0.214f), new Vector3(0.05f, 0.05f, 0.01f), d.eyes);
                    B(head, new Vector3(0.12f, 0.35f, 0.213f), new Vector3(0.07f, 0.07f, 0.01f), new Color(0.8f, 0.1f, 0.1f));
                    var gourd = new Color(0.78f, 0.62f, 0.42f);
                    Shapes.Ball(torso, new Vector3(0, 0.22f, -0.34f), new Vector3(0.48f, 0.5f, 0.42f), gourd);
                    Shapes.Ball(torso, new Vector3(0, 0.6f, -0.32f), new Vector3(0.3f, 0.3f, 0.28f), gourd);
                    B(torso, new Vector3(0, 0.35f, 0), new Vector3(0.58f, 0.07f, 0.34f), new Color(0.6f, 0.5f, 0.35f), Quaternion.Euler(0, 0, 40));
                    break;

                case "itachi":
                    B(torso, new Vector3(0, 0.3f, 0), new Vector3(0.62f, 0.7f, 0.38f), d.outfit);
                    B(torso, new Vector3(0, 0.62f, 0), new Vector3(0.52f, 0.2f, 0.42f), d.outfit);
                    B(hips, new Vector3(0, -0.32f, 0), new Vector3(0.6f, 0.62f, 0.37f), d.outfit);
                    var cloud = new Color(0.85f, 0.08f, 0.08f);
                    Shapes.Ball(torso, new Vector3(0.14f, 0.3f, 0.19f), new Vector3(0.2f, 0.11f, 0.02f), cloud);
                    Shapes.Ball(torso, new Vector3(-0.12f, 0.12f, -0.19f), new Vector3(0.22f, 0.12f, 0.02f), cloud);
                    Shapes.Ball(hips, new Vector3(-0.15f, -0.35f, 0.186f), new Vector3(0.2f, 0.11f, 0.02f), cloud);
                    Shapes.Ball(hips, new Vector3(0.12f, -0.4f, -0.186f), new Vector3(0.2f, 0.11f, 0.02f), cloud);
                    Cap(head, d.hair);
                    B(head, new Vector3(0, 0.3f, -0.17f), new Vector3(0.48f, 0.3f, 0.12f), d.hair);
                    B(head, new Vector3(0.21f, 0.18f, 0.12f), new Vector3(0.05f, 0.34f, 0.12f), d.hair);
                    B(head, new Vector3(-0.21f, 0.18f, 0.12f), new Vector3(0.05f, 0.34f, 0.12f), d.hair);
                    B(head, new Vector3(0, 0.12f, -0.26f), new Vector3(0.08f, 0.28f, 0.08f), d.hair);
                    Band(head, new Color(0.15f, 0.15f, 0.2f));
                    B(head, new Vector3(0, 0.33f, 0.237f), new Vector3(0.2f, 0.012f, 0.01f), Black);
                    break;

                case "zabuza":
                    B(torso, new Vector3(0, 0.32f, 0.001f), new Vector3(0.58f, 0.07f, 0.345f), new Color(0.3f, 0.25f, 0.2f), Quaternion.Euler(0, 0, 35));
                    B(torso, new Vector3(0, 0.32f, 0.002f), new Vector3(0.58f, 0.07f, 0.345f), new Color(0.3f, 0.25f, 0.2f), Quaternion.Euler(0, 0, -35));
                    Cap(head, d.hair);
                    B(head, new Vector3(0, 0.1f, 0.005f), new Vector3(0.452f, 0.2f, 0.432f), new Color(0.88f, 0.88f, 0.84f));
                    Band(head, d.band);
                    var bladeRot = Quaternion.Euler(0, 0, 25);
                    Vector3 bc = new Vector3(0.1f, 0.3f, -0.26f);
                    B(torso, bc, new Vector3(0.5f, 1.7f, 0.05f), new Color(0.72f, 0.74f, 0.78f), bladeRot);
                    B(torso, bc + bladeRot * new Vector3(0, 1.1f, 0), new Vector3(0.08f, 0.5f, 0.08f), new Color(0.35f, 0.22f, 0.12f), bladeRot);
                    break;

                case "rogue":
                    Cap(head, d.hair);
                    B(head, new Vector3(0, 0.1f, 0.005f), new Vector3(0.452f, 0.2f, 0.432f), d.outfit2 * 0.8f);
                    Band(head, d.band);
                    B(torso, new Vector3(0, 0.33f, 0), new Vector3(0.6f, 0.46f, 0.36f), d.outfit * 0.8f);
                    break;

                default: // villager
                    Cap(head, d.hair);
                    if (d.hair.r > 0.35f)
                        B(head, new Vector3(0, 0.5f, 0), new Vector3(0.75f, 0.06f, 0.75f), new Color(0.85f, 0.75f, 0.45f));
                    break;
            }
        }

        static void Cap(Transform head, Color c) => B(head, new Vector3(0, 0.4f, -0.02f), new Vector3(0.47f, 0.14f, 0.47f), c);

        static void Spike(Transform head, Color c, Vector3 basePos, Vector3 dir, float len, float w)
        {
            dir.Normalize();
            B(head, basePos + dir * len * 0.5f, new Vector3(w, len, w), c, Quaternion.FromToRotation(Vector3.up, dir));
        }

        static void Band(Transform head, Color cloth, float y = 0.33f, float tilt = 0f)
        {
            var rot = Quaternion.Euler(0, 0, tilt);
            B(head, new Vector3(0, y, 0), new Vector3(0.46f, 0.08f, 0.44f), cloth, rot);
            B(head, rot * new Vector3(0, 0, 0.226f) + new Vector3(0, y, 0), new Vector3(0.22f, 0.085f, 0.02f), Metal, rot);
        }

        static GameObject B(Transform p, Vector3 pos, Vector3 size, Color c, Quaternion? rot = null)
            => Shapes.Box(p, pos, size, c, false, rot);

        static Transform Pivot(string n, Transform p, Vector3 pos)
        {
            var t = new GameObject(n).transform;
            t.SetParent(p, false);
            t.localPosition = pos;
            return t;
        }
    }
}
