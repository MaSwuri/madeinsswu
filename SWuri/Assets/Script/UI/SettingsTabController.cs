using System;
using UnityEngine;
using UnityEngine.UI;

// 설정창 탭 전환 (탭 버튼 On Click은 비워 두기)
public class SettingsTabController : MonoBehaviour
{
    [Serializable]
    public class Tab
    {
        public Button button;        // 탭 버튼
        public GameObject page;      // 탭 내용
        public GameObject underline; // 선택 표시 (없어도 됨)
    }

    [SerializeField] private Tab[] tabs;

    // 탭 버튼 클릭 자동 연결
    private void Awake()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;   // 클릭 시 사용할 번호 저장

            if (tabs[i].button == null)
            {
                Debug.LogError($"[SettingsTabController] Tabs의 Element {i}에 Button이 없습니다.", this);
                continue;
            }

            if (tabs[i].page == null)
                Debug.LogError($"[SettingsTabController] Tabs의 Element {i}에 Page가 없습니다.", this);

            tabs[i].button.onClick.AddListener(() => ShowTab(index));
        }
    }

    // 설정창을 열 때마다 첫 번째 탭
    private void OnEnable() => ShowTab(0);

    // 선택한 탭만 표시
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