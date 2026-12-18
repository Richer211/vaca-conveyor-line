using UnityEngine;
using UnityEngine.Rendering;

namespace Vaca.Conveyors
{
    public static class UrpMaterialUtility
    {
        static Shader lit;
        static Shader unlit;

        public static Shader LitShader()
        {
            if (lit == null)
                lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            return lit;
        }

        public static Shader UnlitShader()
        {
            if (unlit == null)
                unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            return unlit;
        }

        public static Material Solid(Color color)
        {
            var material = new Material(LitShader());
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            material.color = color;
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 0.15f);
            return material;
        }

        public static Material FlowArrow()
        {
            var material = new Material(UnlitShader());
            var texture = BuildChevronTexture();
            if (material.HasProperty("_BaseMap"))
                material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", new Color(0.15f, 0.85f, 1f, 0.9f));
            material.color = new Color(0.15f, 0.85f, 1f, 0.9f);
            if (material.HasProperty("_Cull"))
                material.SetInt("_Cull", (int)CullMode.Off);
            MakeTransparent(material);
            return material;
        }

        public static Material Grid(float cellWorldSize, float groundSize)
        {
            var material = new Material(LitShader());
            var texture = BuildGridTexture();
            if (material.HasProperty("_BaseMap"))
                material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 0.08f);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", 0f);
            float repeats = groundSize / Mathf.Max(0.25f, cellWorldSize);
            material.mainTextureScale = new Vector2(repeats, repeats);
            if (material.HasProperty("_BaseMap"))
                material.SetTextureScale("_BaseMap", new Vector2(repeats, repeats));
            return material;
        }

        public static void Upgrade(GameObject root)
        {
            var shader = LitShader();
            if (shader == null)
                return;

            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var sources = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < sources.Length; i++)
                {
                    var source = sources[i];
                    if (source != null && source.shader != null && source.shader.name.Contains("Universal Render Pipeline"))
                        continue;
                    sources[i] = Convert(source, shader);
                    changed = true;
                }

                if (changed)
                    renderer.sharedMaterials = sources;
            }
        }

        static Material Convert(Material source, Shader shader)
        {
            var material = new Material(shader);
            Color color = Color.white;
            Texture texture = null;
            if (source != null)
            {
                if (source.HasProperty("_BaseColor"))
                    color = source.GetColor("_BaseColor");
                else if (source.HasProperty("_Color"))
                    color = source.GetColor("_Color");

                if (source.HasProperty("_BaseMap"))
                    texture = source.GetTexture("_BaseMap");
                if (texture == null && source.HasProperty("_MainTex"))
                    texture = source.GetTexture("_MainTex");

                if (source.HasProperty("_BumpMap"))
                {
                    var normal = source.GetTexture("_BumpMap");
                    if (normal != null && material.HasProperty("_BumpMap"))
                    {
                        material.SetTexture("_BumpMap", normal);
                        material.EnableKeyword("_NORMALMAP");
                    }
                }
            }

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            material.color = color;
            if (texture != null && material.HasProperty("_BaseMap"))
                material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 0.35f);
            return material;
        }

        static void MakeTransparent(Material material)
        {
            if (material.HasProperty("_Surface"))
                material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend"))
                material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_ZWrite"))
                material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        static Texture2D BuildChevronTexture()
        {
            const int width = 64;
            const int height = 16;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int phase = x % 16;
                    int fromTip = 12 - phase;
                    int dy = Mathf.Abs(y - (height / 2));
                    bool on = fromTip >= 0 && fromTip <= 5 && dy <= fromTip;
                    pixels[y * width + x] = on
                        ? new Color32(255, 255, 255, 230)
                        : new Color32(255, 255, 255, 0);
                }
            }

            texture.SetPixels32(pixels);
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;
            texture.Apply();
            return texture;
        }

        static Texture2D BuildGridTexture()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            var floor = new Color(0.62f, 0.64f, 0.62f);
            var line = new Color(0.5f, 0.52f, 0.5f);
            var major = new Color(0.38f, 0.42f, 0.4f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isMajor = x % 64 == 0 || y % 64 == 0;
                    bool isLine = x % 16 == 0 || y % 16 == 0;
                    pixels[y * size + x] = isMajor ? major : isLine ? line : floor;
                }
            }

            texture.SetPixels(pixels);
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Point;
            texture.Apply();
            return texture;
        }
    }
}
