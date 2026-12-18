using System;
using UnityEngine;
using UnityEngine.UI;

public class SettingsTabController : MonoBehaviour
{
    [Serializable]
    public class Tab
    {
        public Button button;
        public GameObject page;
        public GameObject underline;
    }

    [SerializeField] private Tab[] tabs;

    private void Awake()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i; // 각 페이지 번호 저장

            if (tabs[i].button == null)
            {
                Debug.LogError($"Tabs의 Element {i}에 Button이 연결되지 않았습니다.", this);
                continue;
            }

            if (tabs[i].page == null)
                Debug.LogError($"Tabs의 Element {i}에 Page가 연결되지 않았습니다.", this);

            tabs[i].button.onClick.AddListener(() => ShowTab(index));
        }
    }

    // 설정창 열 때마다 첫번째 창 표시.
    private void OnEnable() => ShowTab(0);

    public void ShowTab(int index)
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            bool selected = i == index;

            if (tabs[i].page != null)
                tabs[i].page.SetActive(selected);

            if (tabs[i].underline != null)
                tabs[i].underline.SetActive(selected);
        }
    }
}