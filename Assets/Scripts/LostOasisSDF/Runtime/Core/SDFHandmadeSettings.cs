using System;

using UnityEngine;

namespace LostOasis.SDF
{
    // =======================================================================
    // HANDMADE LOOK
    //
    // Three effects that make a flat SDF shape read as cut, sewn or printed by
    // hand: a wobbly hand-cut edge (that can "boil" at a few frames a second),
    // a running stitch inset from the edge, and an outline printed slightly
    // off register. Each one is its own local keyword, so a graphic that uses
    // none of them pays nothing.
    // =======================================================================

    /// <summary>A hand-cut edge: value noise added to the distance field.</summary>
    [Serializable]
    public struct SDFWobbleSettings
    {
        public bool enabled;
        [Tooltip("How far the edge wanders, in pixels. 1.5-4 reads as cut paper.")]
        public float amount;
        [Tooltip("Bumps per 100 px of edge. Low is gentle and wavy, high is ragged.")]
        public float frequency;
        [Tooltip("Re-seeds the wobble this many times a second (0 = still). About 6 is the classic boiling-line look. The game's quality setting can hold it still.")]
        public float boilFps;

        public static SDFWobbleSettings Default => new SDFWobbleSettings
        {
            enabled = false, amount = 2.5f, frequency = 2.2f, boilFps = 0f
        };

        public float Padding => enabled ? Mathf.Max(0f, amount) * 1.3f : 0f;

        public void WriteTo(SDFPropertyWriter w)
        {
            if (!enabled || amount <= 0f) return;
            w.Keyword(SDFShaderIDs.KW_Wobble);
            w.Vector(SDFShaderIDs.WobbleParams, new Vector4(amount, frequency * 0.01f, Mathf.Max(0f, boilFps), 0f));
        }
    }

    /// <summary>A running stitch (dashed thread) inset from the edge.</summary>
    [Serializable]
    public struct SDFStitchSettings
    {
        public bool enabled;
        public Color color;
        [Tooltip("Thread thickness in pixels.")]
        public float width;
        [Tooltip("Distance from the edge to the centre of the thread, in pixels.")]
        public float inset;
        [Tooltip("Length of one stitch in pixels. Each side is fitted with a whole number of stitches.")]
        public float dash;
        [Tooltip("Gap between stitches in pixels.")]
        public float gap;

        public static SDFStitchSettings Default => new SDFStitchSettings
        {
            enabled = false, color = new Color(1f, 1f, 1f, 0.9f), width = 3f, inset = 9f, dash = 11f, gap = 7f
        };

        public void WriteTo(SDFPropertyWriter w)
        {
            if (!enabled || width <= 0f) return;
            w.Keyword(SDFShaderIDs.KW_Stitch);
            w.Color(SDFShaderIDs.StitchColor, color);
            w.Vector(SDFShaderIDs.StitchParams, new Vector4(width, inset, Mathf.Max(1f, dash), Mathf.Max(0f, gap)));
        }
    }

    /// <summary>
    /// Off-register print: the outline is drawn a few pixels away from the fill, like a two-ink
    /// print where the plates slipped. Needs the outline to be on; costs one extra shape evaluation.
    /// </summary>
    [Serializable]
    public struct SDFPrintSettings
    {
        public bool enabled;
        [Tooltip("Where the ink line lands relative to the fill, in pixels.")]
        public Vector2 offset;

        public static SDFPrintSettings Default => new SDFPrintSettings { enabled = false, offset = new Vector2(2f, -2f) };

        public float Padding => enabled ? Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) : 0f;

        public void WriteTo(SDFPropertyWriter w, bool outlineOn)
        {
            if (!enabled || !outlineOn || offset == Vector2.zero) return;
            w.Keyword(SDFShaderIDs.KW_PrintOffset);
            w.Vector(SDFShaderIDs.PrintOffset, offset);
        }
    }
}
