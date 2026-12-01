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
        private PlayerCombat _combat;
        private GUIStyle _combatStyle;
        private GUIStyle _targetStyle;
        private Sprite _fillSprite;

        private void Start()
        {
            // SceneBuilder's edit-time BindPlayer call did not serialize private runtime references.
            if (_playerHealth == null)
            {
                var player = FindAnyObjectByType<PlayerController>();
                if (player != null) BindPlayer(player.gameObject);
            }
            // Image.Type.Filled requires a sprite; the original builder used null sprites.
            _fillSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0,0,Texture2D.whiteTexture.width,Texture2D.whiteTexture.height), new Vector2(.5f,.5f));
            SetupFill(healthFill); SetupFill(staminaFill);
            if (deathPanel != null) { deathPanel.interactable = false; deathPanel.blocksRaycasts = false; }
        }
        private void SetupFill(Image image)
        {
            if (image == null) return;
            if (image.sprite == null) image.sprite = _fillSprite;
            image.type = Image.Type.Filled; image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = 0; image.raycastTarget = false;
        }
        private void OnDestroy() { if (_fillSprite != null) Destroy(_fillSprite); }

        public void BindPlayer(GameObject player)
        {
            if (player == null) return;
            _playerHealth = player.GetComponent<Health>();
            _playerStamina = player.GetComponent<Stamina>();
            _playerController = player.GetComponent<PlayerController>();
            _combat = player.GetComponent<PlayerCombat>();
        }

        private void OnGUI()
        {
            if (_combat == null || _playerHealth == null || _playerHealth.IsDead || Time.timeScale <= 0f) return;
            if (_combatStyle == null)
            {
                _combatStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.LowerLeft };
                _combatStyle.normal.textColor = new Color(.92f, .85f, .72f);
                _targetStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
                _targetStyle.normal.textColor = Color.white;
            }
            string action = _combat.IsGuarding ? "  |  GUARD" : _combat.UsingHeavy ? "  |  HEAVY" : _combat.ComboStep > 0 ? "  |  COMBO " + _combat.ComboStep : "";
            GUI.Label(new Rect(20, Screen.height - 65, Screen.width - 40, 24), "STYLE: " + _combat.SelectedStyle + action, _combatStyle);
            GUI.Label(new Rect(20, Screen.height - 39, Screen.width - 40, 24), "1/2/3 Style  |  LMB Combo  |  F Heavy  |  RMB Guard  |  Q Lock", _combatStyle);
            var target = ThirdPersonOrbitCamera.LockedTarget;
            var camera = ThirdPersonOrbitCamera.ActiveCamera;
            if (target == null || target.IsDead || camera == null) return;
            Vector3 pos = camera.WorldToScreenPoint(target.transform.position + Vector3.up * 1.65f);
            if (pos.z <= 0 || pos.x < 0 || pos.x > Screen.width || pos.y < 0 || pos.y > Screen.height) return;
            float y = Screen.height - pos.y;
            GUI.Label(new Rect(pos.x - 55, y - 25, 110, 22), "LOCKED", _targetStyle);
            GUI.Box(new Rect(pos.x - 45, y, 90, 8), GUIContent.none);
            var oldColor = GUI.color;
            GUI.color = new Color(.65f, .14f, .11f);
            GUI.DrawTexture(new Rect(pos.x - 43, y + 2, 86 * target.Normalized, 4), Texture2D.whiteTexture);
            GUI.color = oldColor;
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
                else
                {
                    infoText.text = "";
                }
            }
        }
    }
}
