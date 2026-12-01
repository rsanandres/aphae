using UnityEngine;

namespace Aphae.Game
{
    /// <summary>How a part's colour is put on screen.</summary>
    public enum SurfaceKind
    {
        Opaque,       // lit by the look's surface shader
        Glow,         // self-lit: screens, lamp shades, sky cards
        Transparent,  // see-through: glass, ghosts, blob shadows
    }

    /// <summary>
    /// A visible part of the world: a shape, a palette colour and a surface
    /// kind. The style manager turns those into the current look's mesh and
    /// material, and does so again whenever the look or the part changes.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class StyledRenderer : MonoBehaviour
    {
        [SerializeField] Shape shape;
        [SerializeField] Color color = Palette.NoTint;
        [SerializeField] SurfaceKind kind;
        [SerializeField] float glow = 1f;
        [SerializeField] bool flat;

        StyleManager _owner;
        MeshFilter _filter;
        MeshRenderer _renderer;

        public Shape Shape => shape;
        public Color Color => color;
        public SurfaceKind Kind => kind;
        public float Glow => glow;
        /// <summary>
        /// Architecture (floor tiles, wall faces) keeps hard edges in every
        /// look, so pieces that sit flush read as one surface.
        /// </summary>
        public bool Flat { get => flat; set => flat = value; }
        public MeshFilter Filter => _filter != null ? _filter : _filter = GetComponent<MeshFilter>();
        public MeshRenderer Renderer => _renderer != null ? _renderer : _renderer = GetComponent<MeshRenderer>();

        internal void Init(StyleManager owner, Shape partShape, Color partColor, SurfaceKind partKind, float partGlow)
        {
            _owner = owner;
            shape = partShape;
            color = partColor;
            kind = partKind;
            glow = partGlow;
        }

        /// <summary>Change what the part shows (a screen switching on, a ghost turning red).</summary>
        public void Set(Color newColor, SurfaceKind newKind, float newGlow = 1f)
        {
            if (color == newColor && kind == newKind && Mathf.Approximately(glow, newGlow))
                return;
            color = newColor;
            kind = newKind;
            glow = newGlow;
            if (_owner != null)
                _owner.Refresh(this);
        }

        public void SetColor(Color newColor) => Set(newColor, kind, glow);

        void OnDestroy()
        {
            if (_owner != null)
                _owner.Unregister(this);
        }
    }
}
