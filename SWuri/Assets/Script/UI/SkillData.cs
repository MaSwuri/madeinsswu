using UnityEngine;

public enum SkillCategory { Normal, Fire, Nature, Water }

[CreateAssetMenu(fileName = "NewSkill", menuName = "Game/Skill Data")]
public class SkillData : ScriptableObject
{
    public string skillName;
    public string voiceCommand;
    public int freeText;
    public SkillCategory category;
    public Sprite icon;
}