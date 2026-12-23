using System.Collections;
using System.Collections.Generic;
using Frefe.City;
using UnityEngine;

// Shared hit effects for powers and weapons: blasts and single hits that push physics objects,
// knock traffic loose and hurt anything with Health, plus short-lived visual effects.
public static class Impact
{
    static readonly Collider[] Overlaps = new Collider[256];
    static readonly RaycastHit[] Hits = new RaycastHit[32];
    static readonly HashSet<Object> Struck = new();
    static Material _unlit;

    // launch: speed (m/s) given at the centre, falling off to the edge. ignore: the attacker.
    public static void Blast(Vector3 center, float radius, float launch, float damage, Transform ignore)
    {
        Struck.Clear();
        int count = Physics.OverlapSphereNonAlloc(center, radius, Overlaps, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var collider = Overlaps[i];
            if (ignore != null && collider.transform.IsChildOf(ignore)) continue;

            var body = KnockLoose(collider);
            if (body != null && !body.isKinematic && Struck.Add(body))
                body.AddExplosionForce(launch, center, radius, 1f, ForceMode.VelocityChange);

            var health = collider.GetComponentInParent<Health>();
            if (health != null && Struck.Add(health))
            {
                float falloff = 1f - Mathf.Clamp01(Vector3.Distance(center, collider.ClosestPoint(center)) / radius);
                health.TakeDamage(damage * falloff);
            }
        }
    }

    // One hit at a point, e.g. a bullet. force is an impulse in N·s.
    public static void Strike(RaycastHit hit, Vector3 direction, float force, float damage)
    {
        var body = hit.rigidbody;
        if (body != null && !body.isKinematic)
            body.AddForceAtPosition(direction.normalized * force, hit.point, ForceMode.Impulse);
        var health = hit.collider.GetComponentInParent<Health>();
        if (health != null)
            health.TakeDamage(damage);
    }

    // Nearest hit along the ray between minDistance and maxDistance, skipping ignore and its children.
    public static bool Raycast(Ray ray, float minDistance, float maxDistance, Transform ignore, out RaycastHit nearest)
    {
        nearest = default;
        int count = Physics.RaycastNonAlloc(ray, Hits, maxDistance, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var hit = Hits[i];
            if (hit.distance < minDistance || hit.distance >= best) continue;
            if (ignore != null && hit.transform.IsChildOf(ignore)) continue;
            best = hit.distance;
            nearest = hit;
        }
        return best < float.MaxValue;
    }

    // Traffic drives on a kinematic body; hand it to physics so it can be thrown.
    // Returns the collider's body, if it has one.
    public static Rigidbody KnockLoose(Collider collider)
    {
        var car = collider.GetComponentInParent<TrafficCar>();
        if (car == null || !car.enabled) return collider.attachedRigidbody;

        car.enabled = false;
        if (!car.TryGetComponent<Rigidbody>(out var body))
            body = car.gameObject.AddComponent<Rigidbody>();
        body.isKinematic = false;
        body.mass = 1200f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        return body;
    }

    // ---- Visual effects ------------------------------------------------------------------------

    // Unlit material that takes line/trail vertex colours. Null if no suitable shader is in the build.
    public static Material Unlit()
    {
        if (_unlit != null) return _unlit;
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        return shader != null ? _unlit = new Material(shader) : null;
    }

    // An expanding, fading ring along the ground.
    public static void Shockwave(MonoBehaviour host, Vector3 center, float radius, Color color)
    {
        if (Unlit() != null) host.StartCoroutine(ShockwaveRoutine(center, radius, color));
    }

    static IEnumerator ShockwaveRoutine(Vector3 center, float radius, Color color)
    {
        const int points = 48;
        const float duration = 0.4f;
        var ring = NewLine("Shockwave", points);
        ring.transform.position = center + Vector3.up * 0.15f;
        ring.useWorldSpace = false;
        ring.loop = true;

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float r = Mathf.Lerp(0.5f, radius, 1f - (1f - k) * (1f - k));
            for (int i = 0; i < points; i++)
            {
                float angle = i * Mathf.PI * 2f / points;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r));
            }
            color.a = 1f - k;
            ring.startColor = ring.endColor = color;
            ring.widthMultiplier = Mathf.Lerp(0.6f, 0.05f, k);
            yield return null;
        }
        Object.Destroy(ring.gameObject);
    }

    // A straight streak that fades out, e.g. a bullet tracer.
    public static void Tracer(MonoBehaviour host, Vector3 from, Vector3 to, Color color, float width, float duration)
    {
        if (Unlit() != null) host.StartCoroutine(TracerRoutine(from, to, color, width, duration));
    }

    static IEnumerator TracerRoutine(Vector3 from, Vector3 to, Color color, float width, float duration)
    {
        var line = NewLine("Tracer", 2);
        line.SetPosition(0, from);
        line.SetPosition(1, to);
        line.widthMultiplier = width;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            var c = color;
            c.a = 1f - t / duration;
            line.startColor = new Color(c.r, c.g, c.b, c.a * 0.3f);
            line.endColor = c;
            yield return null;
        }
        Object.Destroy(line.gameObject);
    }

    // A point light that fades out, e.g. a muzzle flash or explosion.
    public static void LightFlash(MonoBehaviour host, Vector3 position, Color color, float range, float intensity, float duration)
    {
        host.StartCoroutine(LightRoutine(position, color, range, intensity, duration));
    }

    static IEnumerator LightRoutine(Vector3 position, Color color, float range, float intensity, float duration)
    {
        var light = new GameObject("Flash").AddComponent<Light>();
        light.transform.position = position;
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            light.intensity = intensity * (1f - t / duration);
            yield return null;
        }
        Object.Destroy(light.gameObject);
    }

    public static LineRenderer NewLine(string name, int points)
    {
        var line = new GameObject(name).AddComponent<LineRenderer>();
        line.positionCount = points;
        line.sharedMaterial = Unlit();
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }
}
