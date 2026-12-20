using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// 게임에 있는 모든 스펠 목록 (에셋 1개)
// - GameManager: 시작 스펠(unlockedByDefault) 꺼낼 때
// - DropSystem: 드랍할 스펠 고를 때
[CreateAssetMenu(menuName = "Game/Spell Database", fileName = "SpellDatabase")]
public class SpellDatabase : ScriptableObject
{
    [SerializeField] private List<SpellData> spells = new List<SpellData>();

    public IReadOnlyList<SpellData> All => spells;

    // 게임 시작부터 쓸 수 있는 스펠 (Normal 3개)
    public IEnumerable<SpellData> DefaultSpells => spells.Where(s => s != null && s.unlockedByDefault);

#if UNITY_EDITOR
    [ContextMenu("Fill All SpellData")]
    private void Fill()
    {
        spells = AssetDatabase.FindAssets("t:SpellData")
            .Select(g => AssetDatabase.LoadAssetAtPath<SpellData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(s => s != null)
            .OrderBy(s => s.elementType).ThenBy(s => s.tier).ThenBy(s => s.name)
            .ToList();
        EditorUtility.SetDirty(this);
    }
#endif
}