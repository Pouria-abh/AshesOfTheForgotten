using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Flickers a torch light's intensity, color warmth, and subtle position
    /// for rich, living firelight shadows.
    /// </summary>
    public sealed class TorchFlicker : MonoBehaviour
    {
        [SerializeField] private Light torchLight;
        [SerializeField] private float baseIntensity = 650f;
        [SerializeField] private float flickerAmplitude = 140f;
        [SerializeField] private float flickerSpeed = 8.5f;

        private readonly Color _warmColor = new Color(1f, 0.52f, 0.16f);
        private readonly Color _deepColor = new Color(1f, 0.34f, 0.08f);

        private float _seed;
        private Vector3 _baseLocalPos;

        private void Awake()
        {
            if (torchLight == null) torchLight = GetComponentInChildren<Light>();
            if (torchLight != null) _baseLocalPos = torchLight.transform.localPosition;
            _seed = Random.Range(0f, 100f);
        }

        private void Update()
        {
            if (torchLight == null) return;

            float t = Time.time * flickerSpeed;
            float n1 = Mathf.PerlinNoise(_seed, t);
            float n2 = Mathf.PerlinNoise(_seed + 37.3f, t * 1.9f);
            float combined = (n1 * 0.65f + n2 * 0.35f);

            torchLight.intensity = Mathf.Max(50f, baseIntensity + (combined - 0.5f) * 2f * flickerAmplitude);
            torchLight.color = Color.Lerp(_deepColor, _warmColor, combined);

            // Subtle micro-jitter makes cast shadows dance naturally like real fire.
            float ox = (n1 - 0.5f) * 0.04f;
            float oy = (n2 - 0.5f) * 0.03f;
            torchLight.transform.localPosition = _baseLocalPos + new Vector3(ox, oy, ox * 0.5f);
        }
    }
}