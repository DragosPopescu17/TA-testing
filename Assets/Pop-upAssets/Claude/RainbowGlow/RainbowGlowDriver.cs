using UnityEngine;
using UnityEngine.UI;

/// Animates the TechArt/RainbowGlow material: a fast hue sweep + intensity pop during the card spin,
/// then a slow hue drift with a gentle brightness pulse while idle.
/// Put it on the glow object (SpriteRenderer, MeshRenderer or uGUI Image) and call PlaySpin()
/// at the same moment you start the card's spin animation, or tick Play On Enable.
public class RainbowGlowDriver : MonoBehaviour
{
    [Header("Spin")]
    [SerializeField] float spinDuration = 0.6f;
    [Tooltip("0..1 over the spin, multiplied by Hue Cycles During Spin")]
    [SerializeField] AnimationCurve hueDuringSpin = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("How far the rainbow slides during the spin. 1 = one full trip round the colour wheel")]
    [SerializeField] float hueCyclesDuringSpin = 0.75f;
    [Tooltip("Intensity multiplier over the spin. Ends at 1 so it hands off cleanly to idle")]
    [SerializeField] AnimationCurve intensityDuringSpin = new AnimationCurve(
        new Keyframe(0f, 0f), new Keyframe(0.35f, 2.2f), new Keyframe(1f, 1f));

    [Header("Idle")]
    [SerializeField] float baseIntensity = 1.5f;
    [Tooltip("Cycles per second. Keep it low - the reference barely drifts")]
    [SerializeField] float idleHueSpeed = 0.04f;
    [SerializeField, Range(0f, 0.5f)] float idlePulseAmount = 0.1f;
    [SerializeField] float idlePulseFrequency = 1.2f;

    [SerializeField] bool playOnEnable = true;

    static readonly int HueOffsetId = Shader.PropertyToID("_HueOffset");
    static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    Renderer _renderer;
    MaterialPropertyBlock _block;
    Material _uiMaterial;

    float _hue;
    float _spinStartHue;
    float _spinTime = -1f;   // < 0 means not spinning
    float _idleTime;

    void Awake()
    {
        _renderer = GetComponent<Renderer>();
        if (_renderer != null)
        {
            _block = new MaterialPropertyBlock();   // keeps batching / SRP batcher friendly
        }
        else if (TryGetComponent(out Graphic graphic))
        {
            // uGUI ignores property blocks, so give this Image its own material instance
            _uiMaterial = new Material(graphic.material);
            graphic.material = _uiMaterial;
        }
    }

    void OnDestroy()
    {
        if (_uiMaterial != null) Destroy(_uiMaterial);
    }

    void OnEnable()
    {
        if (playOnEnable) PlaySpin();
    }

    public void PlaySpin()
    {
        _spinStartHue = _hue;
        _spinTime = 0f;
    }

    void Update()
    {
        float intensityMul;

        if (_spinTime >= 0f)
        {
            _spinTime += Time.deltaTime / Mathf.Max(0.0001f, spinDuration);
            float t = Mathf.Clamp01(_spinTime);
            _hue = _spinStartHue + hueDuringSpin.Evaluate(t) * hueCyclesDuringSpin;
            intensityMul = intensityDuringSpin.Evaluate(t);
            if (_spinTime >= 1f) { _spinTime = -1f; _idleTime = 0f; }
        }
        else
        {
            _idleTime += Time.deltaTime;
            _hue += idleHueSpeed * Time.deltaTime;
            intensityMul = 1f + Mathf.Sin(_idleTime * idlePulseFrequency * Mathf.PI * 2f) * idlePulseAmount;
        }

        _hue = Mathf.Repeat(_hue, 1f);
        Apply(_hue, baseIntensity * intensityMul);
    }

    void Apply(float hue, float intensity)
    {
        if (_block != null)
        {
            _renderer.GetPropertyBlock(_block);
            _block.SetFloat(HueOffsetId, hue);
            _block.SetFloat(IntensityId, intensity);
            _renderer.SetPropertyBlock(_block);
        }
        else if (_uiMaterial != null)
        {
            _uiMaterial.SetFloat(HueOffsetId, hue);
            _uiMaterial.SetFloat(IntensityId, intensity);
        }
    }
}
