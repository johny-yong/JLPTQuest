using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using StoryStage;

namespace JLPTQuest
{
    // Additive loads borrow the host scene's input and camera. Opening Dialogue by
    // itself provides a clean preview stage that never writes game progress.
    public sealed class DialogueScene : MonoBehaviour
    {
        public StoryGraph showcase;
        void Start()
        {
            if (SceneManager.GetActiveScene()!=gameObject.scene || SceneManager.sceneCount>1) return;
            if (!EventSystem.current) new GameObject("Stage input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            if (!Camera.main)
            {
                var camera = new GameObject("Stage camera", typeof(Camera), typeof(AudioListener));
                camera.tag="MainCamera";
                camera.GetComponent<Camera>().clearFlags=CameraClearFlags.SolidColor;
            }
            if (!StoryPlayer.Active && !QuestStory.Busy)QuestStory.Preview(showcase,new Playback{preview=true});
        }
    }
}
