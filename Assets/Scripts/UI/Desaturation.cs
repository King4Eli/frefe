using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The grey, darkened, vignetted world GTA shows behind its selection wheels.
// Needs post-processing on the camera; fades on real time so it works in slow motion.
public class Desaturation
{
    readonly Volume _volume;

    public Desaturation(Transform owner)
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var color = profile.Add<ColorAdjustments>(true);
        color.saturation.Override(-85f);
        color.postExposure.Override(-0.4f);
        profile.Add<Vignette>(true).intensity.Override(0.35f);

        var holder = new GameObject("DesaturationFX");
        holder.transform.SetParent(owner, false);
        _volume = holder.AddComponent<Volume>();
        _volume.isGlobal = true;
        _volume.priority = 100f;
        _volume.profile = profile;
        _volume.weight = 0f;
    }

    // Call every frame with whether the effect should be showing.
    public void Fade(bool on)
    {
        _volume.weight = Mathf.MoveTowards(_volume.weight, on ? 1f : 0f, Time.unscaledDeltaTime * 4f);
    }
}
