using System.Collections.Generic;

using UnityEngine;

[CreateAssetMenu(fileName = "New Match Item", menuName = "Match3/MatchItem")]
public class MatchItem : ScriptableObject
{
    public string itemName;
    public int itemID = 1;
    public List<PhaseDetails> phases = new();

    public PhaseDetails GetDetails(Phase phase)
    {
        int id = ((int)phase);
        if(phase is Phase.colorbomb)
        {
            return Gameplay.Instance.board.GetColorBombPhase();
        }
        if(id > phases.Count - 1)
        {
            Debug.Log($"{itemName} of {phase} out of bounds of list {phases.Count}");
            return phases[0];
        }
        return phases.Find(p => p.phase == phase);
    }
    public enum Phase { normal, horizontalStriped, verticalStriped, bomb, search, colorbomb, target, locked};

    [System.Serializable]
    public class PhaseDetails
    {
        public Sprite icon;
        public Phase phase;
        public int reward;
        public float sizeMultiplier = 1;
        public AudioClip oncreate;
        public AudioClip ondestroy;
        public AudioClip onUse;
        public Gradient trailGradient;
    }
}
