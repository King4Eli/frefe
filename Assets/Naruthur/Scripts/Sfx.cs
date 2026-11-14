using UnityEngine;

namespace Naruthur
{
    /// <summary>Tiny synthesized sound kit so the game has audio without any imported assets.</summary>
    public static class Sfx
    {
        public static AudioClip hit, heavy, swing, boom, jutsu, charge, block, poof, jump, ko;
        static AudioSource[] pool;
        static int idx;
        static Transform listener;
        const int SR = 22050;

        public static void Init(GameObject host)
        {
            listener = host.transform;
            pool = new AudioSource[12];
            for (int i = 0; i < pool.Length; i++)
            {
                var s = host.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                pool[i] = s;
            }
            var r = new System.Random(7);
            hit = MakeHit(r, 110f, 0.18f, 0.9f);
            heavy = MakeHit(r, 60f, 0.35f, 1f);
            swing = MakeSwing(r);
            boom = MakeBoom(r);
            jutsu = MakeSweep("jutsu", 0.45f, 300f, 1100f, 0.3f, r);
            charge = MakeSweep("charge", 0.6f, 200f, 900f, 0.3f, r);
            block = MakeBlock(r);
            poof = MakePoof(r);
            jump = MakeSweep("jump", 0.14f, 250f, 600f, 0.25f, r);
            ko = MakeSweep("ko", 0.8f, 420f, 70f, 0.45f, r);
        }

        public static void Play(AudioClip c, Vector3 pos, float vol = 1f)
        {
            if (pool == null || c == null) return;
            float d = listener ? Vector3.Distance(listener.position, pos) : 0f;
            float v = vol * Mathf.Clamp01(1f - d / 70f);
            if (v < 0.02f) return;
            var s = pool[idx];
            idx = (idx + 1) % pool.Length;
            s.pitch = Random.Range(0.92f, 1.08f);
            s.PlayOneShot(c, v);
        }

        public static void Play2D(AudioClip c, float vol = 1f)
        {
            if (pool == null || c == null) return;
            var s = pool[idx];
            idx = (idx + 1) % pool.Length;
            s.pitch = 1f;
            s.PlayOneShot(c, vol);
        }

        static float N(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

        static AudioClip Clip(string name, float[] d)
        {
            float peak = 0.001f;
            foreach (var x in d) peak = Mathf.Max(peak, Mathf.Abs(x));
            float g = peak > 0.95f ? 0.95f / peak : 1f;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
            var c = AudioClip.Create(name, d.Length, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }

        static AudioClip MakeHit(System.Random r, float freq, float len, float amp)
        {
            int n = (int)(len * SR);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                lp += 0.35f * (N(r) - lp);
                d[i] = (lp * Mathf.Exp(-t * 30f) * 0.8f + Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * 16f)) * amp;
            }
            return Clip("hit", d);
        }

        static AudioClip MakeSwing(System.Random r)
        {
            float len = 0.22f;
            int n = (int)(len * SR);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float a = Mathf.Lerp(0.05f, 0.35f, t / len);
                lp += a * (N(r) - lp);
                d[i] = lp * Mathf.Sin(Mathf.PI * t / len) * 0.6f;
            }
            return Clip("swing", d);
        }

        static AudioClip MakeBoom(System.Random r)
        {
            float len = 1f;
            int n = (int)(len * SR);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                lp += 0.08f * (N(r) - lp);
                d[i] = lp * Mathf.Exp(-t * 4f) * 2.5f + Mathf.Sin(2f * Mathf.PI * 45f * t) * Mathf.Exp(-t * 5f) * 0.8f;
            }
            return Clip("boom", d);
        }

        static AudioClip MakeSweep(string name, float len, float f0, float f1, float amp, System.Random r)
        {
            int n = (int)(len * SR);
            var d = new float[n];
            float ph = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float k = t / len;
                float f = Mathf.Lerp(f0, f1, k);
                ph += 2f * Mathf.PI * f / SR;
                lp += 0.2f * (N(r) - lp);
                float env = Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 1.2f));
                d[i] = (Mathf.Sin(ph) + Mathf.Sin(ph * 2.01f) * 0.3f + lp * 0.4f) * env * amp;
            }
            return Clip(name, d);
        }

        static AudioClip MakeBlock(System.Random r)
        {
            int n = (int)(0.25f * SR);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 1400f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 2100f * t)) * Mathf.Exp(-t * 18f) * 0.4f
                       + N(r) * Mathf.Exp(-t * 60f) * 0.3f;
            }
            return Clip("block", d);
        }

        static AudioClip MakePoof(System.Random r)
        {
            int n = (int)(0.35f * SR);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                lp += 0.12f * (N(r) - lp);
                d[i] = lp * Mathf.Exp(-t * 9f) * 2f;
            }
            return Clip("poof", d);
        }
    }
}
