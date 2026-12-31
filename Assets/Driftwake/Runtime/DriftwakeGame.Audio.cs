using UnityEngine;

namespace Driftwake
{
    public sealed partial class DriftwakeGame
    {
        AudioSource musicSource, ambienceSource, fireSource, electricalSource, gunSource;
        AudioClip menuClip, themeClip, criticalClip, gameoverClip, ambienceClip;
        AudioClip gunClip, reloadClip, asteroidClip, enemyClip, fireClip, electricalClip;
        Light[] emergencyLights;
        AudioClip currentMusic;
        float lastGunSound;
        bool wasReloading;

        static AudioClip LoadAudio(string name) =>
            Resources.Load<AudioClip>("DriftwakeAudio/" + name);

        AudioSource AudioChannel(bool loop, float volume)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0;
            source.volume = volume;
            return source;
        }

        void PrepareAudio()
        {
            menuClip = LoadAudio("Menu"); themeClip = LoadAudio("Theme");
            criticalClip = LoadAudio("Critical"); gameoverClip = LoadAudio("Gameover");
            ambienceClip = LoadAudio("Ambience"); gunClip = LoadAudio("MachineGun");
            reloadClip = LoadAudio("Reload"); asteroidClip = LoadAudio("Asteroids");
            enemyClip = LoadAudio("EnemyGun"); fireClip = LoadAudio("Fire");
            electricalClip = LoadAudio("Electrical");
            musicSource = AudioChannel(true,.32f);
            ambienceSource = AudioChannel(true,.18f);
            fireSource = AudioChannel(true,.13f);
            electricalSource = AudioChannel(true,.12f);
            gunSource = AudioChannel(true,.3f);
            ambienceSource.clip = ambienceClip;
            fireSource.clip = fireClip; electricalSource.clip = electricalClip;
            gunSource.clip = gunClip;
            emergencyLights = new Light[3];
            for (int i = 0; i < emergencyLights.Length; i++)
            {
                var obj = new GameObject("Emergency cabin light");
                obj.transform.SetParent(cabin,false);
                obj.transform.localPosition = new Vector3(0,2.2f,2f-i*3.5f);
                var light = obj.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1,.025f,.012f);
                light.range = 6;
                light.cullingMask = 1 << 8;
                light.enabled = false;
                emergencyLights[i] = light;
            }
        }

        static void SetLoop(AudioSource source, bool active)
        {
            if (!source || !source.clip) return;
            if (active && !source.isPlaying) source.Play();
            else if (!active && source.isPlaying) source.Stop();
        }

        void UpdateGameAudio()
        {
            if (!musicSource) return;
            int state = IsSpawned ? phase.Value : 0;
            bool critical = state == 1 && hullHealth.Value < 20;
            AudioClip next = introActive ? null : state == 2 ? gameoverClip : critical ? criticalClip :
                state == 1 ? themeClip : menuClip;
            if (next != currentMusic)
            {
                musicSource.Stop();
                currentMusic = next;
                musicSource.clip = next;
                musicSource.loop = state != 2;
                if (next) musicSource.Play();
            }
            SetLoop(ambienceSource,state == 1);
            bool fire = false, electrical = false;
            if (state == 1)
                for (int i = 0; i < faults.Count; i++)
                {
                    fire |= faults[i] == 1;
                    electrical |= faults[i] == 2;
                }
            SetLoop(fireSource,fire); SetLoop(electricalSource,electrical);
            if (gunSource.isPlaying && (state != 1 || Time.unscaledTime-lastGunSound > .22f))
                gunSource.Stop();
            bool reloading = state == 1 && reloadReadout.Value > 0;
            if (reloading && !wasReloading && reloadClip) speaker.PlayOneShot(reloadClip,.4f);
            wasReloading = reloading;
        }

        void PlayGameEffect(int kind)
        {
            if (!speaker) return;
            if (kind == 0 && gunClip && gunSource)
            {
                lastGunSound = Time.unscaledTime;
                if (!gunSource.isPlaying) gunSource.Play();
                return;
            }
            AudioClip clip = kind == 1 ? asteroidClip : kind == 2 ? enemyClip :
                kind == 3 ? electricalClip : null;
            if (clip) speaker.PlayOneShot(clip,.32f);
            else if (kind >= 0 && kind < sounds.Length)
                speaker.PlayOneShot(sounds[kind],.25f);
        }

        void UpdateEmergencyLights()
        {
            if (emergencyLights == null) return;
            bool active = IsSpawned && phase.Value == 1 && hullHealth.Value < 20;
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2);
            foreach (var light in emergencyLights)
            {
                if (!light) continue;
                light.enabled = active;
                if (active) light.intensity = .3f + pulse * 3;
            }
        }
    }
}
