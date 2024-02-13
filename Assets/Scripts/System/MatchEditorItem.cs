using System.Collections.Generic;

using UnityEngine;

[CreateAssetMenu(fileName = "New Match Editor Item", menuName = "Match3/MatchEditorItem")]
public class MatchEditorItem : ScriptableObject
{
    public string itemName;
    public SlotType slotType;
    public Sprite icon;
}
