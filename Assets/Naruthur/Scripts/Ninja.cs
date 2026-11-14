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

    /// <summary>Builds a smooth, rounded character from capsules/spheres/cones with per-character hair and gear.</summary>
    public static class NinjaBuilder
    {
        static readonly Color Metal = new Color(0.78f, 0.8f, 0.84f);
        static readonly Color Black = new Color(0.05f, 0.05f, 0.06f);
        static readonly Color EyeWhite = new Color(0.97f, 0.97f, 0.95f);

        public static NinjaAnimator Build(Transform root, CharacterDef d)
        {
            var an = root.gameObject.AddComponent<NinjaAnimator>();
            var visual = Pivot("Visual", root, Vector3.zero);
            var hips = Pivot("Hips", visual, new Vector3(0, 0.95f, 0));
            var torso = Pivot("Torso", hips, Vector3.zero);
            var head = Pivot("Head", torso, new Vector3(0, 0.66f, 0));
            var armR = Pivot("ArmR", torso, new Vector3(0.34f, 0.56f, 0));
            var armL = Pivot("ArmL", torso, new Vector3(-0.34f, 0.56f, 0));
            var legR = Pivot("LegR", hips, new Vector3(0.13f, -0.05f, 0));
            var legL = Pivot("LegL", hips, new Vector3(-0.13f, -0.05f, 0));

            Color sleeve = d.sleeve.a > 0f ? d.sleeve : d.outfit;

            // Body
            Cap(torso, new Vector3(0, 0.32f, 0), new Vector3(0.52f, 0.36f, 0.34f), d.outfit, 0.2f);
            Sph(torso, new Vector3(0, 0.52f, 0), new Vector3(0.62f, 0.2f, 0.34f), d.outfit);
            Sph(hips, new Vector3(0, -0.02f, 0), new Vector3(0.46f, 0.28f, 0.32f), d.outfit2);
            Cap(torso, new Vector3(0, 0.64f, 0), new Vector3(0.14f, 0.08f, 0.14f), d.skin);

            // Head and face
            Sph(head, new Vector3(0, 0.22f, 0), new Vector3(0.46f, 0.48f, 0.44f), d.skin, 0.3f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Sph(head, new Vector3(sx * 0.095f, 0.235f, 0.2f), new Vector3(0.11f, 0.09f, 0.05f), EyeWhite, 0.6f);
                Sph(head, new Vector3(sx * 0.095f, 0.232f, 0.222f), new Vector3(0.06f, 0.075f, 0.02f), d.eyes, 0.8f);
                Sph(head, new Vector3(sx * 0.225f, 0.22f, 0f), new Vector3(0.05f, 0.1f, 0.07f), d.skin);
            }
            Sph(head, new Vector3(0, 0.17f, 0.225f), new Vector3(0.04f, 0.05f, 0.04f), d.skin * 0.95f);
            B(head, new Vector3(0, 0.1f, 0.205f), new Vector3(0.08f, 0.012f, 0.01f), d.skin * 0.6f);

            foreach (var arm in new[] { armR, armL })
            {
                Sph(arm, Vector3.zero, new Vector3(0.2f, 0.2f, 0.2f), sleeve);
                Cap(arm, new Vector3(0, -0.19f, 0), new Vector3(0.16f, 0.21f, 0.16f), sleeve);
                Cap(arm, new Vector3(0, -0.45f, 0), new Vector3(0.14f, 0.17f, 0.14f), d.skin, 0.3f);
                Sph(arm, new Vector3(0, -0.64f, 0.01f), new Vector3(0.14f, 0.15f, 0.12f), d.skin, 0.3f);
            }
            var handR = Pivot("HandR", armR, new Vector3(0, -0.72f, 0.05f));

            foreach (var leg in new[] { legR, legL })
            {
                Cap(leg, new Vector3(0, -0.24f, 0), new Vector3(0.21f, 0.27f, 0.21f), d.outfit2);
                Cap(leg, new Vector3(0, -0.62f, 0), new Vector3(0.18f, 0.24f, 0.18f), d.outfit2);
                Sph(leg, new Vector3(0, -0.86f, 0.05f), new Vector3(0.18f, 0.12f, 0.3f), d.shoes, 0.3f);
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
                    Sph(torso, new Vector3(0, 0.56f, 0), new Vector3(0.64f, 0.2f, 0.37f), Black);
                    B(torso, new Vector3(0, 0.33f, 0.172f), new Vector3(0.04f, 0.5f, 0.02f), new Color(0.9f, 0.9f, 0.9f));
                    HairCap(head, d.hair);
                    for (int i = 0; i < 10; i++)
                    {
                        float a = i * 36f * Mathf.Deg2Rad;
                        Spike(head, d.hair, new Vector3(Mathf.Cos(a) * 0.1f, 0.4f, Mathf.Sin(a) * 0.1f - 0.02f), new Vector3(Mathf.Cos(a) * 0.9f, 0.75f, Mathf.Sin(a) * 0.9f), 0.3f, 0.15f);
                    }
                    Spike(head, d.hair, new Vector3(0, 0.44f, 0), new Vector3(0.2f, 1f, -0.3f), 0.32f, 0.16f);
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 0.14f + i * 0.03f;
                        B(head, new Vector3(0.14f, y, 0.185f), new Vector3(0.08f, 0.01f, 0.01f), Black, Quaternion.Euler(0, -35, 0));
                        B(head, new Vector3(-0.14f, y, 0.185f), new Vector3(0.08f, 0.01f, 0.01f), Black, Quaternion.Euler(0, 35, 0));
                    }
                    Band(head, d.band);
                    break;

                case "sasuke":
                    HairCap(head, d.hair);
                    for (int i = 0; i < 6; i++)
                        Spike(head, d.hair, new Vector3(Mathf.Lerp(-0.12f, 0.12f, i / 5f), 0.36f, -0.12f), new Vector3(Mathf.Lerp(-0.7f, 0.7f, i / 5f), 0.55f, -1f), 0.36f, 0.16f);
                    Sph(head, new Vector3(0.2f, 0.18f, 0.12f), new Vector3(0.07f, 0.3f, 0.12f), d.hair);
                    Sph(head, new Vector3(-0.2f, 0.18f, 0.12f), new Vector3(0.07f, 0.3f, 0.12f), d.hair);
                    Sph(torso, new Vector3(0, 0.6f, -0.12f), new Vector3(0.5f, 0.22f, 0.18f), d.outfit);
                    Band(head, d.band);
                    break;

                case "sakura":
                    HairCap(head, d.hair);
                    Sph(head, new Vector3(0, 0.16f, -0.12f), new Vector3(0.5f, 0.5f, 0.26f), d.hair);
                    Sph(head, new Vector3(0.2f, 0.18f, 0.08f), new Vector3(0.08f, 0.32f, 0.2f), d.hair);
                    Sph(head, new Vector3(-0.2f, 0.18f, 0.08f), new Vector3(0.08f, 0.32f, 0.2f), d.hair);
                    Band(head, d.band, 0.38f);
                    break;

                case "kakashi":
                    Sph(torso, new Vector3(0, 0.33f, 0), new Vector3(0.6f, 0.62f, 0.42f), new Color(0.38f, 0.46f, 0.28f));
                    foreach (float sx in new[] { -0.14f, 0.14f })
                        B(torso, new Vector3(sx, 0.36f, 0.2f), new Vector3(0.12f, 0.14f, 0.05f), new Color(0.32f, 0.39f, 0.24f));
                    HairCap(head, d.hair);
                    Vector3[] dirs = { new Vector3(-0.5f, 1, -0.2f), new Vector3(-0.2f, 1, 0), new Vector3(-0.8f, 0.8f, -0.3f), new Vector3(0, 1, -0.4f), new Vector3(-0.4f, 0.9f, 0.25f), new Vector3(0.2f, 1f, -0.1f) };
                    foreach (var dir in dirs) Spike(head, d.hair, new Vector3(0, 0.38f, -0.02f), dir, 0.44f, 0.2f);
                    Sph(head, new Vector3(0, 0.11f, 0.01f), new Vector3(0.48f, 0.3f, 0.46f), d.outfit);
                    Band(head, d.band, 0.33f, 12f);
                    Sph(head, new Vector3(-0.095f, 0.24f, 0.21f), new Vector3(0.13f, 0.11f, 0.05f), d.band);
                    break;

                case "lee":
                    Sph(head, new Vector3(0, 0.34f, -0.02f), new Vector3(0.52f, 0.4f, 0.5f), d.hair, 0.7f);
                    Sph(head, new Vector3(0, 0.22f, -0.08f), new Vector3(0.5f, 0.4f, 0.38f), d.hair, 0.7f);
                    B(head, new Vector3(0.095f, 0.3f, 0.205f), new Vector3(0.14f, 0.05f, 0.03f), Black);
                    B(head, new Vector3(-0.095f, 0.3f, 0.205f), new Vector3(0.14f, 0.05f, 0.03f), Black);
                    Ring(hips, new Vector3(0, 0.06f, 0), 0.26f, 0.08f, d.band);
                    Cap(legR, new Vector3(0, -0.66f, 0), new Vector3(0.22f, 0.16f, 0.22f), d.shoes);
                    Cap(legL, new Vector3(0, -0.66f, 0), new Vector3(0.22f, 0.16f, 0.22f), d.shoes);
                    break;

                case "gaara":
                    HairCap(head, d.hair);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 45f * Mathf.Deg2Rad;
                        Spike(head, d.hair, new Vector3(Mathf.Cos(a) * 0.1f, 0.4f, Mathf.Sin(a) * 0.1f), new Vector3(Mathf.Cos(a), 0.9f, Mathf.Sin(a)), 0.2f, 0.14f);
                    }
                    Sph(head, new Vector3(0.095f, 0.235f, 0.196f), new Vector3(0.14f, 0.12f, 0.05f), Black);
                    Sph(head, new Vector3(-0.095f, 0.235f, 0.196f), new Vector3(0.14f, 0.12f, 0.05f), Black);
                    B(head, new Vector3(0.11f, 0.34f, 0.19f), new Vector3(0.06f, 0.06f, 0.02f), new Color(0.8f, 0.1f, 0.1f), Quaternion.Euler(-25, 0, 0));
                    var gourd = new Color(0.82f, 0.66f, 0.45f);
                    Sph(torso, new Vector3(0, 0.22f, -0.34f), new Vector3(0.5f, 0.52f, 0.44f), gourd, 0.3f);
                    Sph(torso, new Vector3(0, 0.6f, -0.32f), new Vector3(0.3f, 0.3f, 0.28f), gourd, 0.3f);
                    B(torso, new Vector3(0, 0.35f, 0), new Vector3(0.6f, 0.07f, 0.38f), new Color(0.6f, 0.5f, 0.35f), Quaternion.Euler(0, 0, 40));
                    break;

                case "itachi":
                    Cap(torso, new Vector3(0, 0.3f, 0), new Vector3(0.62f, 0.42f, 0.4f), d.outfit);
                    Sph(torso, new Vector3(0, 0.62f, 0), new Vector3(0.48f, 0.24f, 0.42f), d.outfit);
                    Shapes.Solid(MeshGen.Cylinder(0.28f, 0.68f, 1.2f, 16, 1f), hips, new Vector3(0, 0.05f, 0), Mats.Get(d.outfit, 0.2f), false, Quaternion.Euler(180, 0, 0));
                    var cloud = new Color(0.85f, 0.08f, 0.08f);
                    Sph(torso, new Vector3(0.14f, 0.3f, 0.2f), new Vector3(0.2f, 0.11f, 0.03f), cloud);
                    Sph(torso, new Vector3(-0.12f, 0.12f, -0.2f), new Vector3(0.22f, 0.12f, 0.03f), cloud);
                    Sph(hips, new Vector3(-0.15f, -0.38f, 0.3f), new Vector3(0.2f, 0.11f, 0.03f), cloud, 0.2f, Quaternion.Euler(-10, 0, 0));
                    Sph(hips, new Vector3(0.12f, -0.45f, -0.31f), new Vector3(0.2f, 0.11f, 0.03f), cloud, 0.2f, Quaternion.Euler(10, 0, 0));
                    HairCap(head, d.hair);
                    Sph(head, new Vector3(0, 0.26f, -0.12f), new Vector3(0.5f, 0.42f, 0.26f), d.hair);
                    Sph(head, new Vector3(0.2f, 0.16f, 0.1f), new Vector3(0.06f, 0.36f, 0.12f), d.hair);
                    Sph(head, new Vector3(-0.2f, 0.16f, 0.1f), new Vector3(0.06f, 0.36f, 0.12f), d.hair);
                    Cap(head, new Vector3(0, 0.1f, -0.25f), new Vector3(0.08f, 0.14f, 0.08f), d.hair);
                    Band(head, new Color(0.15f, 0.15f, 0.2f));
                    B(head, new Vector3(0, 0.33f, 0.246f), new Vector3(0.18f, 0.012f, 0.01f), Black);
                    break;

                case "zabuza":
                    B(torso, new Vector3(0, 0.32f, 0.01f), new Vector3(0.6f, 0.07f, 0.38f), new Color(0.3f, 0.25f, 0.2f), Quaternion.Euler(0, 0, 35));
                    B(torso, new Vector3(0, 0.32f, 0.012f), new Vector3(0.6f, 0.07f, 0.38f), new Color(0.3f, 0.25f, 0.2f), Quaternion.Euler(0, 0, -35));
                    HairCap(head, d.hair);
                    Sph(head, new Vector3(0, 0.11f, 0.01f), new Vector3(0.48f, 0.3f, 0.46f), new Color(0.9f, 0.9f, 0.86f));
                    Band(head, d.band);
                    var bladeRot = Quaternion.Euler(0, 0, 25);
                    Vector3 bc = new Vector3(0.1f, 0.3f, -0.28f);
                    Shapes.Make(PrimitiveType.Cube, torso, bc, new Vector3(0.5f, 1.7f, 0.04f), new Color(0.75f, 0.77f, 0.8f), false, bladeRot, 0.85f);
                    Cap(torso, bc + bladeRot * new Vector3(0, 1.1f, 0), new Vector3(0.08f, 0.26f, 0.08f), new Color(0.35f, 0.22f, 0.12f), 0.2f, bladeRot);
                    break;

                case "rogue":
                    HairCap(head, d.hair);
                    Sph(head, new Vector3(0, 0.11f, 0.01f), new Vector3(0.48f, 0.3f, 0.46f), d.outfit2 * 0.8f);
                    Band(head, d.band);
                    Sph(torso, new Vector3(0, 0.33f, 0), new Vector3(0.6f, 0.6f, 0.42f), d.outfit * 0.8f);
                    break;

                default: // villager
                    HairCap(head, d.hair);
                    if (d.hair.r > 0.35f)
                        Shapes.Solid(MeshGen.Cone(0.42f, 0.22f, 16, 1f), head, new Vector3(0, 0.42f, 0), Mats.Textured(Surf.Roof, new Color(0.9f, 0.8f, 0.5f)), false);
                    break;
            }
        }

        static void HairCap(Transform head, Color c) => Sph(head, new Vector3(0, 0.32f, -0.03f), new Vector3(0.5f, 0.38f, 0.5f), c, 0.35f);

        static void Spike(Transform head, Color c, Vector3 basePos, Vector3 dir, float len, float w)
        {
            dir.Normalize();
            var go = Shapes.MeshObj(Shapes.Cone, head, basePos, new Vector3(w * 1.4f, len, w * 1.4f), c, false, Quaternion.FromToRotation(Vector3.up, dir));
            go.GetComponent<Renderer>().sharedMaterial = Mats.Get(c, 0.35f);
        }

        static void Ring(Transform p, Vector3 pos, float radius, float height, Color c, float tilt = 0f)
            => Shapes.Make(PrimitiveType.Cylinder, p, pos, new Vector3(radius * 2f, height / 2f, radius * 2f), c, false, Quaternion.Euler(0, 0, tilt));

        static void Band(Transform head, Color cloth, float y = 0.33f, float tilt = 0f)
        {
            var rot = Quaternion.Euler(0, 0, tilt);
            Ring(head, new Vector3(0, y, -0.01f), 0.245f, 0.075f, cloth, tilt);
            Shapes.Make(PrimitiveType.Cube, head, rot * new Vector3(0, 0, 0.235f) + new Vector3(0, y, 0), new Vector3(0.2f, 0.08f, 0.025f), Metal, false, rot, 0.85f);
        }

        static GameObject Sph(Transform p, Vector3 pos, Vector3 size, Color c, float smooth = 0.2f, Quaternion? rot = null)
            => Shapes.Make(PrimitiveType.Sphere, p, pos, size, c, false, rot, smooth);

        /// <summary>Capsule whose scale is (diameterX, halfHeight, diameterZ) like Unity's primitive.</summary>
        static GameObject Cap(Transform p, Vector3 pos, Vector3 scale, Color c, float smooth = 0.2f, Quaternion? rot = null)
            => Shapes.Make(PrimitiveType.Capsule, p, pos, scale, c, false, rot, smooth);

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
