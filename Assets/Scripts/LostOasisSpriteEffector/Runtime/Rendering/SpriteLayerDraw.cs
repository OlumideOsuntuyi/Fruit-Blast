// LostOasis.SpriteEffector — SpriteLayerDraw.cs
using UnityEngine;

namespace LostOasis.SpriteEffector
{
    /// <summary>
    /// One extra pass over the deformed sprite mesh: a transformed, recoloured copy.
    /// Shadows, 3D extrusion slices, mirror reflections and outline samples are all just these.
    ///
    /// Passes are appended into a single mesh in call order, so the order you emit them in IS
    /// the painter order. That is why the whole layer stack costs zero extra draw calls — it
    /// costs vertices, which is the budget to actually watch.
    /// </summary>
    public struct SpriteLayerDraw
    {
        /// <summary>Applied around <see cref="pivot"/>. Ignored unless <see cref="useMatrix"/> is set.</summary>
        public Matrix4x4 matrix;
        public bool useMatrix;
        public Vector3 pivot;

        /// <summary>Applied after the matrix. Z is a real depth offset, which gives true parallax
        /// on world sprites and on a perspective canvas.</summary>
        public Vector3 offset;

        /// <summary>Multiplied onto the source vertex colour.</summary>
        public Color tint;

        /// <summary>RGB is lerped towards this by <see cref="solidAmount"/> before the tint.
        /// Use it for flat shadows and extrusion side walls.</summary>
        public Color solid;
        public float solidAmount;
        public float alpha;

        /// <summary>Linear alpha ramp along local Y. Disabled when gradMaxY &lt;= gradMinY.</summary>
        public float gradMinY, gradMaxY, gradAlphaMin, gradAlphaMax;

        public static SpriteLayerDraw Default => new SpriteLayerDraw
        {
            matrix = Matrix4x4.identity,
            useMatrix = false,
            pivot = Vector3.zero,
            offset = Vector3.zero,
            tint = Color.white,
            solid = Color.black,
            solidAmount = 0f,
            alpha = 1f,
            gradMinY = 0f, gradMaxY = 0f, gradAlphaMin = 1f, gradAlphaMax = 1f
        };
    }
}
