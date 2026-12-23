using UnityEngine;

// A thrown grenade that explodes when its fuse runs out, hurting anyone nearby — thrower included.
public class Grenade : MonoBehaviour
{
    public Color FlashColor = new(1f, 0.6f, 0.2f);

    float _explodeAt, _radius, _launch, _damage;
    MonoBehaviour _effectsHost;

    // effectsHost runs the explosion's visual effects, since the grenade itself is destroyed.
    public void Arm(float fuse, float radius, float launch, float damage, MonoBehaviour effectsHost)
    {
        _explodeAt = Time.time + fuse;
        _radius = radius;
        _launch = launch;
        _damage = damage;
        _effectsHost = effectsHost;
    }

    void Update()
    {
        if (Time.time < _explodeAt) return;

        var center = transform.position;
        Impact.Blast(center, _radius, _launch, _damage, transform);
        if (_effectsHost != null)
        {
            Impact.Shockwave(_effectsHost, center, _radius, FlashColor);
            Impact.LightFlash(_effectsHost, center + Vector3.up, FlashColor, _radius * 2f, 12f, 0.4f);
        }
        Destroy(gameObject);
    }
}
