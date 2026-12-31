using UnityEngine;
using UnityEngine.Video;

namespace Driftwake
{
    public sealed partial class DriftwakeGame
    {
        VideoPlayer introPlayer;
        RenderTexture introTexture;
        AudioSource introAudio;
        bool introActive, introEnding;
        float introStart, introFadeStart, introRevealStart = -1;

        void PrepareIntro()
        {
#if UNITY_EDITOR
            if (UseScriptedControls) return;
#endif
            var clip = Resources.Load<VideoClip>("AsteroidChasePreview");
            if (!clip) return;
            introTexture = new RenderTexture(1280,720,0);
            introTexture.Create();
            introAudio = gameObject.AddComponent<AudioSource>();
            introAudio.playOnAwake = false;
            introPlayer = gameObject.AddComponent<VideoPlayer>();
            introPlayer.playOnAwake = false;
            introPlayer.clip = clip;
            introPlayer.renderMode = VideoRenderMode.RenderTexture;
            introPlayer.targetTexture = introTexture;
            introPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            if (clip.audioTrackCount > 0) introPlayer.SetTargetAudioSource(0,introAudio);
            introPlayer.loopPointReached += IntroFinished;
            introPlayer.errorReceived += IntroError;
            introActive = true;
            introStart = Time.unscaledTime;
            introPlayer.Prepare();
        }

        void IntroFinished(VideoPlayer _) => EndIntro();
        void IntroError(VideoPlayer _,string message)
        {
            Debug.LogWarning("Intro video: " + message);
            EndIntro();
        }

        void EndIntro()
        {
            if (!introActive || introEnding) return;
            introEnding = true;
            introFadeStart = Time.unscaledTime;
        }

        void UpdateIntro()
        {
            if (!introActive) return;
            if (!introEnding && introPlayer.isPrepared && !introPlayer.isPlaying)
                introPlayer.Play();
            if (!introEnding && !introPlayer.isPrepared && Time.unscaledTime-introStart > 10)
                EndIntro();
            if (introEnding && Time.unscaledTime-introFadeStart >= 1.4f)
            {
                introPlayer.Stop();
                introActive = false;
                introRevealStart = Time.unscaledTime;
            }
        }

        void DrawIntroReveal()
        {
            if (introRevealStart < 0) return;
            float alpha = 1-Mathf.Clamp01((Time.unscaledTime-introRevealStart)/1.2f);
            if (alpha <= 0) { introRevealStart=-1; return; }
            Color old = GUI.color;
            GUI.color = new Color(0,0,0,alpha);
            GUI.DrawTexture(new Rect(0,0,1600,900),Texture2D.whiteTexture);
            GUI.color = old;
        }

        void DrawIntro()
        {
            var full = new Rect(0,0,1600,900);
            Color previous = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(full,Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (introPlayer && introPlayer.isPrepared && introTexture)
                GUI.DrawTexture(full,introTexture,ScaleMode.ScaleToFit);
            if (!introEnding && ComicButton(new Rect(35,795,245,72),"←  SKIP",true)) EndIntro();
            float fade = introEnding ? Mathf.Clamp01((Time.unscaledTime-introFadeStart)/1.4f) :
                1-Mathf.Clamp01((Time.unscaledTime-introStart)/.7f);
            GUI.color = new Color(0,0,0,fade);
            GUI.DrawTexture(full,Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void ReleaseIntro()
        {
            if (introPlayer)
            {
                introPlayer.loopPointReached -= IntroFinished;
                introPlayer.errorReceived -= IntroError;
                introPlayer.Stop();
            }
            if (introTexture) { introTexture.Release(); Destroy(introTexture); }
        }
    }
}
