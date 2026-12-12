using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UI
{
    [RequireComponent(typeof(Button))]
    public sealed class MenuButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField, Min(0f)] private float shiftRight = 18f;
        [SerializeField, Range(1f, 1.3f)] private float scaleMultiplier = 1.055f;
        [SerializeField, Min(0f)] private float duration = 0.15f;
        [SerializeField] private AnimationCurve easing = AnimationCurve.EaseInOut(0, 0, 1, 1);

        private Button _button;
        private RectTransform _rect;
        private Vector2 _position;
        private Vector3 _scale;
        private Vector4 _padding;
        private bool _inside;
        private float _progress;

        private void OnEnable()
        {
            _button = GetComponent<Button>();
            _rect = (RectTransform)transform;
            _position = _rect.anchoredPosition;
            _scale = _rect.localScale;
            _padding = _button.targetGraphic.raycastPadding;
        }

        public void OnPointerEnter(PointerEventData eventData) => _inside = true;
        public void OnPointerExit(PointerEventData eventData) => _inside = false;

        private void Update()
        {
            float target = _inside && _button.IsInteractable() ? 1f : 0f;
            if (_progress == target) return;
            _progress = duration <= 0f ? target : Mathf.MoveTowards(_progress, target, Time.unscaledDeltaTime / duration);
            Render(_progress == 0f ? 0f : easing.Evaluate(_progress));
        }

        private void Render(float t)
        {
            float offset = shiftRight * t;
            _rect.anchoredPosition = _position + Vector2.right * offset;
            _rect.localScale = _scale * Mathf.LerpUnclamped(1f, scaleMultiplier, t);

            // Keep the original left edge clickable while the button slides away.
            var padding = _padding;
            padding.x -= offset / Mathf.Max(0.001f, _rect.localScale.x);
            _button.targetGraphic.raycastPadding = padding;
        }

        private void OnDisable()
        {
            _inside = false;
            _progress = 0;
            if (_button != null && _button.targetGraphic != null) Render(0);
        }
    }
}
