using System.Collections.Generic;

using FruitBlast;
using FruitBlast.Audio;

using UnityEngine;

/// <summary>
/// The board's scene clips from before the <see cref="SoundBank"/>: swap, chain reaction and the narrator's
/// praise for a long chain. Like <see cref="GameAudioHooks"/> it only listens to <see cref="GameEvents"/>, and
/// each sound steps aside once the bank has a clip for its cue, so the two never double up. Clips play on the
/// shared voices (<see cref="Sfx.PlayClip"/>), so the player's SFX slider and mute apply.
/// </summary>
public class MatchAudio : MonoBehaviour
{
    const int PraiseAtCombo = 3;   // a chain reaching this cascade combo earns a narrator line

    [Tooltip("\"combo\": chain reactions, until the bank has board.cascade. \"narrator\": praise after a long chain.")]
    public List<SoundGroup> groups = new();
    [Tooltip("Accepted swap, until the bank has board.swap.")]
    public AudioClip switchCorrect;
    [Tooltip("Rejected swap, until the bank has board.swap_fail.")]
    public AudioClip switchFail;

    GameData game;

    void OnEnable()
    {
        GameEvents.LevelStarted += OnLevel;
        GameEvents.Tick += OnLevel;
        GameEvents.SwapAccepted += OnSwapAccepted;
        GameEvents.SwapRejected += OnSwapRejected;
        GameEvents.Cascade += OnCascade;
        GameEvents.ChainEnded += OnChainEnded;
    }

    void OnDisable()
    {
        GameEvents.LevelStarted -= OnLevel;
        GameEvents.Tick -= OnLevel;
        GameEvents.SwapAccepted -= OnSwapAccepted;
        GameEvents.SwapRejected -= OnSwapRejected;
        GameEvents.Cascade -= OnCascade;
        GameEvents.ChainEnded -= OnChainEnded;
    }

    void OnLevel(GameData g) => game = g;

    /// <summary>A move has been made, so laying out the board (or restoring a saved one) stays quiet.</summary>
    bool PostMove => game != null && game.data != null && game.MovesLeft < game.data.maxMoves;

    void OnSwapAccepted(Vector2Int from, Vector2Int to)
    {
        if (!Sfx.Has(Cue.BoardSwap)) Sfx.PlayClip(switchCorrect);
    }

    void OnSwapRejected(Vector2Int from, Vector2Int to)
    {
        if (!Sfx.Has(Cue.BoardSwapFail)) Sfx.PlayClip(switchFail);
    }

    void OnCascade(CascadeInfo info)
    {
        if (info.combo < 2 || !PostMove || Sfx.Has(Cue.BoardCascade)) return;
        Group("combo", 0)?.Play(info.combo - 1);
    }

    void OnChainEnded(int combo)
    {
        if (combo < PraiseAtCombo || !PostMove) return;
        Group("narrator", 1)?.Play();
    }

    /// <summary>The group with this name, else the one at <paramref name="index"/> (older scenes), else null.</summary>
    SoundGroup Group(string name, int index)
    {
        for (int i = 0; i < groups.Count; i++)
            if (groups[i] != null && groups[i].name == name) return groups[i];
        return index < groups.Count ? groups[index] : null;
    }

    [System.Serializable]
    public class Sound
    {
        public string name;
        public AudioClip clip;
    }

    /// <summary>A set of clips played in turn. A group never talks over itself: a play while one is still going is dropped.</summary>
    [System.Serializable]
    public class SoundGroup
    {
        public string name;
        public List<Sound> sounds = new();

        int next;
        float busyUntil;

        /// <summary>Plays the next clip in turn.</summary>
        public void Play() => Play(next);

        /// <summary>Plays clip <paramref name="index"/> (wrapped to the group's size); the one after it is next.</summary>
        public void Play(int index)
        {
            if (sounds.Count == 0) return;
            float now = Time.unscaledTime;
            if (now < busyUntil) return;

            index = (index % sounds.Count + sounds.Count) % sounds.Count;
            next = index + 1;
            var clip = sounds[index]?.clip;
            if (clip != null && Sfx.PlayClip(clip)) busyUntil = now + clip.length;
        }
    }
}
