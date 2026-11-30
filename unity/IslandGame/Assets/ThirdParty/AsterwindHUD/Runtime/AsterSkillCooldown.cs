using UnityEngine;
using UnityEngine.UI;

namespace Asterwind.UI
{
    public sealed class AsterSkillCooldown : MonoBehaviour
    {
        [SerializeField] private Image veil;
        [SerializeField] private Text seconds;
        private float total;
        private float endsAt;
        public bool IsCoolingDown => Time.time < endsAt;

        // Uses scaled game time. The gameplay controller owns casting and input eligibility.
        public void Play(float duration)
        {
            total = Mathf.Max(0f, duration);
            endsAt = Time.time + total;
            Refresh();
        }

        private void OnEnable() => Refresh();
        private void Update() { if (total > 0f) Refresh(); }

        private void Refresh()
        {
            float left = Mathf.Max(0f, endsAt - Time.time);
            bool visible = left > 0f && total > 0f;
            veil.enabled = seconds.enabled = visible;
            if (!visible) { total = 0f; return; }
            veil.fillAmount = left / total;
            int rounded = Mathf.CeilToInt(left);
            if (rounded != lastSecond) { seconds.text = rounded.ToString(); lastSecond = rounded; }
        }

        private int lastSecond = -1;
    }
}
