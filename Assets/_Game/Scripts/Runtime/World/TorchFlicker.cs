using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Flickers a torch light around its base intensity for warm, living firelight.
    /// Cheap sinusoid + noise — no particle system required.
    /// </summary>
    public sealed class TorchFlicker : MonoBehaviour
    {
        [SerializeField] private Light torchLight;
        [SerializeField] private float baseIntensity = 3.2f;
        [SerializeField] private float flickerAmplitude = 0.55f;
        [SerializeField] private float flickerSpeed = 7.5f;

        private float _seed;

        private void Awake()
        {
            if (torchLight == null) torchLight = GetComponent<Light>();
            _seed = Random.Range(0f, 100f);
        }

        private void Update()
        {
            if (torchLight == null) return;
            float noise = Mathf.PerlinNoise(_seed, Time.time * flickerSpeed);
            torchLight.intensity = baseIntensity + (noise - 0.5f) * 2f * flickerAmplitude;
        }
    }
}
