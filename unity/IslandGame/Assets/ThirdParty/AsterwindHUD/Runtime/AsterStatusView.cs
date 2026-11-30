using UnityEngine;
using UnityEngine.UI;

namespace Asterwind.UI
{
    public sealed class AsterStatusView : MonoBehaviour
    {
        [SerializeField] private Image healthFill;
        [SerializeField] private Text healthText;
        [SerializeField] private Text levelText;
        [SerializeField] private Text playerName;

        public void SetHealth(int current, int maximum)
        {
            maximum = Mathf.Max(0, maximum);
            current = Mathf.Clamp(current, 0, maximum);
            healthFill.fillAmount = maximum > 0 ? (float)current / maximum : 0f;
            healthText.text = string.Format("{0:N0} / {1:N0}", current, maximum);
        }

        public void SetProfile(string displayName, int level)
        {
            playerName.text = displayName;
            levelText.text = level.ToString();
        }
    }
}
