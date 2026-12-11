using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest.Experiments
{
    //The buttons along the bottom of the test scene: one per state, a loop switch, and what's playing
    public class RigTestPanel : MonoBehaviour
    {
        [SerializeField] private RyuStates states;
        [SerializeField] private Button[] buttons; //In RyuState order
        [SerializeField] private Toggle loopToggle;
        [SerializeField] private TMP_Text label;

        void Start()
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                var state = (RyuState)i;
                buttons[i].onClick.AddListener(() => states.Play(state));
            }
            loopToggle.isOn = states.LoopOneShots;
            loopToggle.onValueChanged.AddListener(on => states.LoopOneShots = on);
            states.Changed += Show;
            Show(states.Current);
        }

        void OnDestroy()
        {
            if (states != null) states.Changed -= Show;
        }

        private void Show(RyuState state)
        {
            label.text = "Playing: " + state + (RyuStates.IsOneShot(state) ? "  (plays once)" : "  (loops)");
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].GetComponent<Image>().color = i == (int)state ? InkColors.Vermilion : InkColors.Lacquer;
        }
    }
}
