using UnityEngine;

namespace GlistPrison.Interactions
{
    [RequireComponent(typeof(TextMesh))]
    public sealed class WorldSign : MonoBehaviour
    {
        private TextMesh text;
        private Material fontMaterial;

        private void Awake() => Initialize();
        private void OnEnable() => Font.textureRebuilt += OnFontRebuilt;
        private void OnDisable() => Font.textureRebuilt -= OnFontRebuilt;

        public void Initialize()
        {
            text = GetComponent<TextMesh>();
            if (fontMaterial == null)
            {
                fontMaterial = new Material(GetComponent<Renderer>().sharedMaterial) { hideFlags = HideFlags.DontSave };
                GetComponent<Renderer>().sharedMaterial = fontMaterial;
            }
            text.font.RequestCharactersInTexture(text.text, text.fontSize, text.fontStyle);
            fontMaterial.mainTexture = text.font.material.mainTexture;
        }

        private void OnFontRebuilt(Font font)
        {
            if (text != null && font == text.font && fontMaterial != null)
                fontMaterial.mainTexture = font.material.mainTexture;
        }

        private void OnDestroy()
        {
            if (fontMaterial == null) return;
            if (Application.isPlaying) Destroy(fontMaterial);
            else DestroyImmediate(fontMaterial);
        }
    }
}
