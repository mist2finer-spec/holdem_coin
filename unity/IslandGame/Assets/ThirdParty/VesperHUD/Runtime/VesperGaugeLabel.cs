using GlassOrbUI;
using UnityEngine;
using UnityEngine.UI;

namespace Vesper.UI
{
    [ExecuteAlways]
    public sealed class VesperGaugeLabel : MonoBehaviour
    {
        [SerializeField] private GlassOrbHUD gauge;
        [SerializeField] private Text percent;
        private int last = -1;

        private void OnEnable() { last = -1; Refresh(); }
        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (gauge == null || percent == null) return;
            int value = Mathf.RoundToInt(100f * gauge.NormalizedValue);
            if (value == last) return;
            percent.text = value.ToString() + "%";
            last = value;
        }
    }
}
