using UnityEngine;

namespace Driftwake
{
    public sealed class CrewMotion : MonoBehaviour
    {
        public bool shootingCharacter;
        Animation player;
        string idle, walk, shoot, current;
        Vector3 previous;
        float movementUntil;
        bool initialized;

        void Initialize()
        {
            player = GetComponentInChildren<Animation>(true);
            if (player)
                foreach (AnimationState state in player)
                {
                    string name = state.name.ToLowerInvariant();
                    if (name.EndsWith("_idle")) idle = state.name;
                    else if (name.EndsWith("_walk")) walk = state.name;
                    else if (name.EndsWith("_shoot")) shoot = state.name;
                    state.wrapMode = WrapMode.Loop;
                }
            previous = transform.position;
            initialized = true;
        }

        public void Tick(bool firing)
        {
            if (!initialized) Initialize();
            if (!player) return;
            if ((transform.position - previous).sqrMagnitude > .000001f)
                movementUntil = Time.unscaledTime + .15f;
            previous = transform.position;
            string next = shootingCharacter && firing ? shoot :
                Time.unscaledTime < movementUntil ? walk : idle;
            if (string.IsNullOrEmpty(next) || next == current) return;
            current = next;
            player.CrossFade(next,.15f);
        }
    }
}
