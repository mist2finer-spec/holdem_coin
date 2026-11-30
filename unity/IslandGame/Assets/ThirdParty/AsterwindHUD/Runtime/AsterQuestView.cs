using UnityEngine;
using UnityEngine.UI;

namespace Asterwind.UI
{
    public sealed class AsterQuestView : MonoBehaviour
    {
        [SerializeField] private Text category;
        [SerializeField] private Text title;
        [SerializeField] private Text objective;

        public void SetQuest(string titleText, string objectiveText, string categoryText = "")
        {
            title.text = titleText;
            objective.text = objectiveText;
            if (category != null) category.text = categoryText;
        }
    }
}
