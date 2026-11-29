using Game.Combat;
using Game.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Minimal HUD: health and stamina bars plus death text.
    /// References are wired by the scene builder; missing references keep the HUD silent.
    /// </summary>
    public sealed class HUD : MonoBehaviour
    {
        [SerializeField] private Image healthFill;
        [SerializeField] private Image staminaFill;
        [SerializeField] private CanvasGroup deathPanel;
        [SerializeField] private Text infoText;

        private Health _playerHealth;
        private Stamina _playerStamina;
        private PlayerController _playerController;

        public void BindPlayer(GameObject player)
        {
            if (player == null) return;
            _playerHealth = player.GetComponent<Health>();
            _playerStamina = player.GetComponent<Stamina>();
            _playerController = player.GetComponent<PlayerController>();
        }

        private void Update()
        {
            if (_playerHealth != null && healthFill != null)
                healthFill.fillAmount = _playerHealth.Normalized;

            if (_playerStamina != null && staminaFill != null)
                staminaFill.fillAmount = _playerStamina.Normalized;

            if (deathPanel != null && _playerHealth != null)
                deathPanel.alpha = _playerHealth.IsDead ? 1f : 0f;

            if (infoText != null)
            {
                if (_playerHealth != null && _playerHealth.IsDead)
                {
                    infoText.text = "You have fallen. Press R to rise again.";
                }
                else if (_playerController != null && _playerController.IsDodging)
                {
                    infoText.text = "";
                }
            }
        }
    }
}
