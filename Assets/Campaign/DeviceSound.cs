using UQM.Title;
using UnityEngine;

namespace UQM.Campaign
{
    // planets/devices.c uses MENU_SOUND_INVOKED (menu.snd, fourth entry)
    // for both HyperWave casters and the Sun Device.
    internal static class DeviceSound
    {
        internal static float Play(GameObject host)
        {
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = Resources.Load<AudioClip>("Devices/Invoke");
            source.volume = TitleSettings.Current.EffectsVolume;
            source.Play();
            float duration = source.clip.length;
            Object.Destroy(source, duration);
            return duration;
        }
    }
}
