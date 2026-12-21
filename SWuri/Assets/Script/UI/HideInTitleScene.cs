using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class HideInTitleScene : MonoBehaviour
{
    [SerializeField] private string titleSceneName = "0_intro";
    [SerializeField] private GameObject targetButton; // 여기에 MainMenu 버튼 드래그

    private void Awake()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        UpdateVisibility(SceneManager.GetActiveScene().name);
    }

    private void OnEnable()
    {
        UpdateVisibility(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;
        UpdateVisibility(scene.name);
    }

    private void UpdateVisibility(string sceneName)
    {
        if (targetButton == null) return;

        bool isTitle = sceneName == titleSceneName;
        targetButton.SetActive(!isTitle);

        if (targetButton.transform.parent is RectTransform parentRect)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(parentRect);
        }
    }
}
