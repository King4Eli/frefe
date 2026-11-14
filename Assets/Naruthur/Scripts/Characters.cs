using System.Collections.Generic;
using UnityEngine;

namespace Naruthur
{
    public enum JutsuKind { Projectile, Spread, Dash, SelfAoE, TargetAoE, Heal, Buff, Clones, Teleport, Wave }
    public enum BuffType { None, Power, Defense }

    public class Jutsu
    {
        public string name;
        public JutsuKind kind;
        public float cost = 25f, cooldown = 6f, damage = 100f, range = 25f;
        public float size = 1f;      // projectile / effect size
        public float speed = 26f;    // projectile / wave speed
        public float radius = 0f;    // explosion / area radius
        public float castTime = 0.35f, duration = 8f, selfDrain;
        public int count = 1;
        public Color color = Color.white;
        public bool burn, stun, launch, spin;
        public BuffType buff;

        public string Describe()
        {
            switch (kind)
            {
                case JutsuKind.Projectile: return radius > 0 ? "Explosive projectile" : "Projectile";
                case JutsuKind.Spread: return count + "-way projectile volley";
                case JutsuKind.Dash: return launch ? "Charging strike, launches foe" : "Charging strike";
                case JutsuKind.SelfAoE: return "Close-range shockwave";
                case JutsuKind.TargetAoE: return stun ? "Traps & damages target" : burn ? "Black flames burn target" : "Strikes target area";
                case JutsuKind.Heal: return "Restores health";
                case JutsuKind.Buff: return buff == BuffType.Power ? "Boost power & speed" : "Greatly reduce damage";
                case JutsuKind.Clones: return "Summon " + count + " clone" + (count > 1 ? "s" : "") + " to fight";
                case JutsuKind.Teleport: return "Vanish & strike from behind";
                case JutsuKind.Wave: return "Sweeping wave";
            }
            return "";
        }
    }

    public class CharacterDef
    {
        public string id, name, title, bio;
        public float hp = 1000f, chakra = 120f, speed = 9f, power = 1f, defense = 1f;
        public Color skin = new Color(1f, 0.82f, 0.68f);
        public Color outfit, outfit2, hair;
        public Color sleeve = Color.clear;
        public Color eyes = new Color(0.08f, 0.08f, 0.12f);
        public Color band = new Color(0.15f, 0.2f, 0.45f);
        public Color shoes = new Color(0.2f, 0.25f, 0.45f);
        public Jutsu[] jutsus = new Jutsu[0];

        public CharacterDef Clone() => (CharacterDef)MemberwiseClone();
    }

    public static class CharacterDB
    {
        static List<CharacterDef> playable;

        public static List<CharacterDef> Playable
        {
            get { if (playable == null) Build(); return playable; }
        }

        public static CharacterDef Get(string id)
        {
            foreach (var d in Playable) if (d.id == id) return d;
            return Playable[0];
        }

        static Color C(float r, float g, float b) => new Color(r, g, b);

        static Jutsu ShadowClone(int n, float cost, float cd) => new Jutsu
        {
            name = "Shadow Clone Jutsu", kind = JutsuKind.Clones, count = n, cost = cost, cooldown = cd,
            duration = 14f, color = Color.white, castTime = 0.5f, range = 30f
        };

        static Jutsu WaterDragon() => new Jutsu
        {
            name = "Water Dragon Jutsu", kind = JutsuKind.Projectile, damage = 170f, size = 2.2f, speed = 20f, radius = 6.5f,
            range = 34f, cost = 45f, cooldown = 10f, color = C(0.25f, 0.55f, 1f), castTime = 0.6f
        };

        static void Build()
        {
            playable = new List<CharacterDef>();

            playable.Add(new CharacterDef
            {
                id = "naruto", name = "Naruto Uzumaki", title = "Knucklehead Ninja",
                bio = "Hyperactive hero of the Leaf with endless stamina and a vast chakra reserve. Never goes back on his word.",
                hp = 1050, chakra = 140, speed = 9.2f, power = 1.0f,
                outfit = C(1f, 0.5f, 0.08f), outfit2 = C(1f, 0.5f, 0.08f), hair = C(1f, 0.85f, 0.2f),
                eyes = C(0.15f, 0.35f, 0.9f),
                jutsus = new[]
                {
                    new Jutsu { name = "Rasengan", kind = JutsuKind.Dash, damage = 150, range = 13, cost = 30, cooldown = 6, color = C(0.3f, 0.75f, 1f), size = 1.1f },
                    ShadowClone(2, 40, 18),
                    new Jutsu { name = "Rasenshuriken", kind = JutsuKind.Projectile, damage = 230, size = 1.4f, speed = 26, radius = 7, range = 40, cost = 65, cooldown = 15, color = C(0.75f, 0.95f, 1f), castTime = 0.7f },
                }
            });

            playable.Add(new CharacterDef
            {
                id = "sasuke", name = "Sasuke Uchiha", title = "Last of the Uchiha",
                bio = "A prodigy of the Uchiha clan wielding fire and lightning, with the Sharingan to read every move.",
                hp = 950, chakra = 125, speed = 9.6f, power = 1.1f,
                outfit = C(0.12f, 0.15f, 0.32f), outfit2 = C(0.85f, 0.85f, 0.88f), hair = C(0.07f, 0.07f, 0.12f),
                eyes = C(0.8f, 0.05f, 0.05f),
                jutsus = new[]
                {
                    new Jutsu { name = "Fireball Jutsu", kind = JutsuKind.Projectile, damage = 120, size = 1.4f, speed = 22, radius = 5, range = 32, cost = 25, cooldown = 5, color = C(1f, 0.45f, 0.1f) },
                    new Jutsu { name = "Chidori", kind = JutsuKind.Dash, damage = 165, range = 15, cost = 35, cooldown = 7, color = C(0.55f, 0.75f, 1f), size = 1f },
                    new Jutsu { name = "Phoenix Flower Jutsu", kind = JutsuKind.Spread, count = 5, damage = 42, size = 0.55f, speed = 30, radius = 1.5f, range = 30, cost = 25, cooldown = 6, color = C(1f, 0.35f, 0.05f) },
                }
            });

            playable.Add(new CharacterDef
            {
                id = "sakura", name = "Sakura Haruno", title = "Medical Ninja",
                bio = "Pupil of the Fifth Hokage. Pinpoint chakra control gives her monstrous strength and healing arts.",
                hp = 1100, chakra = 120, speed = 8.7f, power = 1.15f,
                outfit = C(0.82f, 0.12f, 0.15f), outfit2 = C(0.25f, 0.25f, 0.28f), hair = C(1f, 0.6f, 0.75f),
                eyes = C(0.2f, 0.6f, 0.35f), band = C(0.82f, 0.12f, 0.15f),
                jutsus = new[]
                {
                    new Jutsu { name = "Cherry Blossom Impact", kind = JutsuKind.SelfAoE, damage = 175, radius = 6.5f, cost = 30, cooldown = 7, color = C(1f, 0.55f, 0.75f), launch = true },
                    new Jutsu { name = "Mystic Palm", kind = JutsuKind.Heal, damage = 280, cost = 45, cooldown = 15, color = C(0.3f, 1f, 0.45f), castTime = 0.5f },
                    new Jutsu { name = "Shuriken Barrage", kind = JutsuKind.Spread, count = 3, damage = 32, size = 0.35f, speed = 40, range = 30, cost = 10, cooldown = 2.2f, color = C(0.6f, 0.6f, 0.65f), castTime = 0.15f },
                }
            });

            playable.Add(new CharacterDef
            {
                id = "kakashi", name = "Kakashi Hatake", title = "Copy Ninja",
                bio = "Elite Jonin who has copied over a thousand jutsu. Calm, calculating and lightning fast.",
                hp = 1000, chakra = 150, speed = 9.6f, power = 1.05f,
                outfit = C(0.13f, 0.17f, 0.3f), outfit2 = C(0.13f, 0.17f, 0.3f), hair = C(0.85f, 0.86f, 0.9f),
                jutsus = new[]
                {
                    new Jutsu { name = "Lightning Blade", kind = JutsuKind.Dash, damage = 175, range = 16, cost = 35, cooldown = 7, color = C(0.65f, 0.85f, 1f), size = 1.1f },
                    WaterDragon(),
                    ShadowClone(1, 30, 15),
                }
            });

            playable.Add(new CharacterDef
            {
                id = "lee", name = "Rock Lee", title = "Handsome Devil of the Leaf",
                bio = "Can't mold ninjutsu, so he mastered taijutsu instead. Unmatched speed and the forbidden Eight Gates.",
                hp = 1150, chakra = 90, speed = 11f, power = 1.25f,
                outfit = C(0.22f, 0.55f, 0.2f), outfit2 = C(0.22f, 0.55f, 0.2f), hair = C(0.05f, 0.05f, 0.07f),
                band = C(0.8f, 0.1f, 0.1f), shoes = C(0.85f, 0.5f, 0.15f),
                jutsus = new[]
                {
                    new Jutsu { name = "Leaf Hurricane", kind = JutsuKind.SelfAoE, damage = 115, radius = 4.5f, cost = 15, cooldown = 4, color = C(0.5f, 0.9f, 0.4f), spin = true, castTime = 0.1f },
                    new Jutsu { name = "Primary Lotus", kind = JutsuKind.Dash, damage = 205, range = 11, cost = 30, cooldown = 9, color = C(0.9f, 0.3f, 0.2f), launch = true, castTime = 0.2f, size = 0.8f },
                    new Jutsu { name = "Eight Gates Release", kind = JutsuKind.Buff, buff = BuffType.Power, duration = 10, selfDrain = 10, cost = 40, cooldown = 25, color = C(0.3f, 1f, 0.4f), castTime = 0.6f },
                }
            });

            playable.Add(new CharacterDef
            {
                id = "gaara", name = "Gaara", title = "Kazekage of the Sand",
                bio = "Jinchuriki of the One-Tail. His sand moves on its own to shield him and crush his enemies.",
                hp = 1200, chakra = 155, speed = 8.2f, power = 1.0f, defense = 1.1f,
                outfit = C(0.5f, 0.14f, 0.15f), outfit2 = C(0.35f, 0.1f, 0.12f), hair = C(0.8f, 0.15f, 0.1f),
                eyes = C(0.45f, 0.8f, 0.75f), shoes = C(0.3f, 0.25f, 0.2f),
                jutsus = new[]
                {
                    new Jutsu { name = "Sand Coffin", kind = JutsuKind.TargetAoE, damage = 155, radius = 3.2f, range = 32, stun = true, launch = true, cost = 35, cooldown = 8, color = C(0.85f, 0.72f, 0.45f) },
                    new Jutsu { name = "Sand Shield", kind = JutsuKind.Buff, buff = BuffType.Defense, duration = 6, cost = 30, cooldown = 15, color = C(0.85f, 0.72f, 0.45f) },
                    new Jutsu { name = "Sand Tsunami", kind = JutsuKind.Wave, damage = 145, size = 7, speed = 22, range = 22, cost = 50, cooldown = 12, color = C(0.82f, 0.68f, 0.42f), castTime = 0.55f },
                }
            });

            playable.Add(new CharacterDef
            {
                id = "itachi", name = "Itachi Uchiha", title = "Akatsuki",
                bio = "Master of genjutsu and the Mangekyo Sharingan. His black flames of Amaterasu burn without end.",
                hp = 980, chakra = 150, speed = 10f, power = 1.15f,
                outfit = C(0.06f, 0.06f, 0.08f), outfit2 = C(0.06f, 0.06f, 0.08f), hair = C(0.06f, 0.06f, 0.09f),
                eyes = C(0.9f, 0.05f, 0.05f), skin = C(0.98f, 0.85f, 0.75f),
                jutsus = new[]
                {
                    new Jutsu { name = "Great Fireball", kind = JutsuKind.Projectile, damage = 160, size = 2.4f, speed = 20, radius = 7, range = 34, cost = 35, cooldown = 7, color = C(1f, 0.4f, 0.05f), castTime = 0.5f },
                    new Jutsu { name = "Amaterasu", kind = JutsuKind.TargetAoE, damage = 60, radius = 2.5f, range = 30, burn = true, cost = 50, cooldown = 14, color = C(0.1f, 0.02f, 0.12f) },
                    new Jutsu { name = "Crow Clone", kind = JutsuKind.Teleport, damage = 95, range = 25, cost = 20, cooldown = 6, color = C(0.05f, 0.05f, 0.05f), castTime = 0.2f },
                }
            });

            playable.Add(new CharacterDef
            {
                id = "zabuza", name = "Zabuza Momochi", title = "Demon of the Hidden Mist",
                bio = "Rogue swordsman of the Mist. Silent killing and water style, backed by his giant Executioner's Blade.",
                hp = 1150, chakra = 115, speed = 8.8f, power = 1.25f,
                outfit = C(1f, 0.82f, 0.68f), outfit2 = C(0.35f, 0.38f, 0.42f), hair = C(0.08f, 0.08f, 0.08f),
                sleeve = C(0.35f, 0.38f, 0.42f), band = C(0.35f, 0.38f, 0.42f), shoes = C(0.25f, 0.25f, 0.28f),
                jutsus = new[]
                {
                    WaterDragon(),
                    new Jutsu { name = "Hidden Mist Assassination", kind = JutsuKind.Teleport, damage = 130, range = 22, cost = 30, cooldown = 8, color = C(0.8f, 0.85f, 0.9f), castTime = 0.25f },
                    new Jutsu { name = "Water Prison", kind = JutsuKind.TargetAoE, damage = 70, radius = 2.8f, range = 26, stun = true, cost = 30, cooldown = 10, color = C(0.3f, 0.55f, 1f) },
                }
            });
        }

        static readonly Jutsu[] RoguePool =
        {
            new Jutsu { name = "Fire Style: Fireball", kind = JutsuKind.Projectile, damage = 80, size = 1f, speed = 22, radius = 4, range = 28, cost = 20, cooldown = 6, color = new Color(1f, 0.45f, 0.1f) },
            new Jutsu { name = "Kunai Barrage", kind = JutsuKind.Spread, count = 3, damage = 25, size = 0.3f, speed = 38, range = 28, cost = 8, cooldown = 3, color = new Color(0.6f, 0.6f, 0.65f), castTime = 0.15f },
            new Jutsu { name = "Earth Spikes", kind = JutsuKind.TargetAoE, damage = 90, radius = 3f, range = 24, launch = true, cost = 25, cooldown = 8, color = new Color(0.5f, 0.38f, 0.25f) },
            new Jutsu { name = "Wind Blade", kind = JutsuKind.Wave, damage = 80, size = 5, speed = 26, range = 16, cost = 25, cooldown = 8, color = new Color(0.75f, 0.95f, 0.8f), castTime = 0.4f },
            new Jutsu { name = "Lightning Bolt", kind = JutsuKind.Projectile, damage = 70, size = 0.6f, speed = 34, radius = 2.5f, range = 30, cost = 18, cooldown = 5, color = new Color(0.7f, 0.85f, 1f) },
        };

        static readonly string[] RogueNames = { "Rogue Ninja", "Sound Ninja", "Rain Ninja", "Bandit Shinobi", "Missing-nin" };
        static readonly Color[] DullColors =
        {
            new Color(0.35f, 0.3f, 0.25f), new Color(0.25f, 0.28f, 0.22f), new Color(0.3f, 0.3f, 0.35f),
            new Color(0.45f, 0.38f, 0.3f), new Color(0.2f, 0.22f, 0.28f), new Color(0.4f, 0.25f, 0.35f),
        };

        public static CharacterDef Rogue(System.Random r)
        {
            var d = new CharacterDef
            {
                id = "rogue", name = RogueNames[r.Next(RogueNames.Length)], title = "Enemy", bio = "",
                hp = 520, chakra = 70, speed = 8.2f, power = 0.85f,
                outfit = DullColors[r.Next(DullColors.Length)], outfit2 = DullColors[r.Next(DullColors.Length)],
                hair = new Color(0.1f + (float)r.NextDouble() * 0.3f, 0.08f + (float)r.NextDouble() * 0.15f, 0.05f),
                band = DullColors[r.Next(DullColors.Length)] * 0.7f, shoes = new Color(0.2f, 0.2f, 0.2f),
            };
            var picks = new List<Jutsu>(RoguePool);
            var chosen = new Jutsu[2];
            for (int i = 0; i < chosen.Length; i++)
            {
                int k = r.Next(picks.Count);
                chosen[i] = picks[k];
                picks.RemoveAt(k);
            }
            d.jutsus = chosen;
            return d;
        }

        static readonly Color[] VillagerColors =
        {
            new Color(0.75f, 0.3f, 0.25f), new Color(0.3f, 0.45f, 0.7f), new Color(0.85f, 0.75f, 0.45f), new Color(0.45f, 0.6f, 0.35f),
            new Color(0.6f, 0.4f, 0.65f), new Color(0.9f, 0.88f, 0.82f), new Color(0.55f, 0.4f, 0.28f), new Color(0.3f, 0.6f, 0.6f),
        };

        public static CharacterDef Villager(System.Random r)
        {
            float tone = 0.75f + (float)r.NextDouble() * 0.25f;
            return new CharacterDef
            {
                id = "villager", name = "Villager",
                outfit = VillagerColors[r.Next(VillagerColors.Length)], outfit2 = VillagerColors[r.Next(VillagerColors.Length)] * 0.7f,
                hair = new Color(0.1f + (float)r.NextDouble() * 0.5f, 0.07f + (float)r.NextDouble() * 0.3f, 0.05f + (float)r.NextDouble() * 0.15f),
                skin = new Color(tone, tone * 0.82f, tone * 0.68f), shoes = new Color(0.3f, 0.22f, 0.15f),
            };
        }
    }
}
