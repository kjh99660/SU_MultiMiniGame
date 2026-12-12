using System.Collections.Generic;
using UnityEngine;

// 툰 셰이더(Resources/Shaders/SU_Toon) 적용. Unity 의존 코드로 GameRunHelper(맵·시각 모델·프랍)와 PlayerUnit(플레이어 형태)이 부른다.
// 모델이 가진 URP Lit 머티리얼을 같은 색·텍스처의 툰 머티리얼로 바꿔 끼운다(원본 머티리얼별로 한 번 만들어 재사용).
// - outline: 외곽선(SRPDefaultUnlit 패스)을 그릴지. 바닥·배경·작은 표식·이펙트는 끈다.
// - glow: 바탕색 × glow만큼 스스로 빛난다(Bloom과 맞물림). glowMaterial이 있으면 이름에 그 글자('|'로 여러 개)가 든 머티리얼만 빛난다.
// 셰이더를 못 찾으면(빌드에서 빠짐 등) 원래 머티리얼을 그대로 둔다.
public static class ToonLook
{
    private const string ShaderPath = "Shaders/SU_Toon";
    private const string ShaderName = "SU/Toon";
    private const string OutlinePass = "SRPDefaultUnlit";

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int EmissionFromBaseId = Shader.PropertyToID("_EmissionFromBase");
    private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
    private static readonly int UnlitId = Shader.PropertyToID("_Unlit");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");

    private static Shader _shader;
    private static bool _searched;
    private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
    private static readonly List<Material> Buffer = new List<Material>();

    public static Shader ToonShader
    {
        get
        {
            if (_searched) return _shader;

            _searched = true;
            _shader = Resources.Load<Shader>(ShaderPath);
            if (_shader == null) _shader = Shader.Find(ShaderName);
            if (_shader == null || !_shader.isSupported)
            {
                Debug.LogWarning("툰 셰이더(Resources/" + ShaderPath + ")를 쓸 수 없어 원래 머티리얼로 그립니다.");
                _shader = null;
            }

            return _shader;
        }
    }

    // unlit: 조명·그늘을 무시하고 바탕색 그대로(판 위 색 표식이 후처리와 불빛에 묻히지 않게)
    public static void Apply(GameObject root, bool outline, float glow = 0f, string glowMaterial = null, float outlineWidth = 1.2f, bool unlit = false)
    {
        if (root == null || ToonShader == null) return;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer body = renderers[i];
            if (!(body is MeshRenderer) && !(body is SkinnedMeshRenderer)) continue;

            body.GetSharedMaterials(Buffer);
            bool changed = false;
            for (int m = 0; m < Buffer.Count; m++)
            {
                Material source = Buffer[m];
                if (source == null) continue;

                bool lit = glow > 0f && Matches(source.name, glowMaterial);
                Material toon = Convert(source, outline, lit ? glow : 0f, outlineWidth, unlit);
                if (toon == source) continue;

                Buffer[m] = toon;
                changed = true;
            }

            if (changed) body.sharedMaterials = Buffer.ToArray();
        }
    }

    // filter가 비었으면 모두, 아니면 '|'로 나눈 글자 중 하나라도 이름에 들어 있으면
    private static bool Matches(string name, string filter)
    {
        if (string.IsNullOrEmpty(filter)) return true;

        string[] parts = filter.Split('|');
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length > 0 && name.Contains(parts[i])) return true;
        }

        return false;
    }

    // 표식·화살표용: 색은 프로퍼티 블록(_BaseColor)으로 바꾸고 그 색으로 빛나는 툰 머티리얼. 셰이더가 없으면 null
    public static Material Glow(string name, float glow)
    {
        if (ToonShader == null) return null;

        string key = "@" + name + "/" + glow.ToString("0.##");
        if (Cache.TryGetValue(key, out Material material) && material != null) return material;

        material = new Material(ToonShader) { name = name };
        material.SetFloat(EmissionFromBaseId, glow);
        material.SetShaderPassEnabled(OutlinePass, false);
        Cache[key] = material;
        return material;
    }

    private static Material Convert(Material source, bool outline, float glow, float outlineWidth, bool unlit)
    {
        if (source.shader == ToonShader) return source;
        // 반투명 머티리얼은 그대로 둔다(툰 셰이더는 불투명만).
        if (source.renderQueue >= 2450 && source.HasProperty(SurfaceId) && source.GetFloat(SurfaceId) > 0.5f) return source;

        string key = source.GetInstanceID() + "/" + (outline ? outlineWidth.ToString("0.#") : "-") + "/" + glow.ToString("0.##") + (unlit ? "/u" : "");
        if (Cache.TryGetValue(key, out Material toon) && toon != null) return toon;

        toon = new Material(ToonShader) { name = source.name + "_Toon" };
        int map = source.HasProperty(BaseMapId) ? BaseMapId : source.HasProperty(MainTexId) ? MainTexId : -1;
        if (map != -1 && source.GetTexture(map) != null)
        {
            toon.SetTexture(BaseMapId, source.GetTexture(map));
            toon.SetTextureScale(BaseMapId, source.GetTextureScale(map));
            toon.SetTextureOffset(BaseMapId, source.GetTextureOffset(map));
        }

        if (source.HasProperty(BaseColorId)) toon.SetColor(BaseColorId, source.GetColor(BaseColorId));
        else if (source.HasProperty(ColorId)) toon.SetColor(BaseColorId, source.GetColor(ColorId));

        // 원본에 발광이 켜져 있으면 그대로 옮긴다.
        if (source.IsKeywordEnabled("_EMISSION") && source.HasProperty(EmissionColorId)) toon.SetColor(EmissionColorId, source.GetColor(EmissionColorId));
        toon.SetFloat(EmissionFromBaseId, glow);
        toon.SetFloat(UnlitId, unlit ? 1f : 0f);

        toon.SetShaderPassEnabled(OutlinePass, outline);
        toon.SetFloat(OutlineWidthId, outline ? outlineWidth : 0f);
        Cache[key] = toon;
        return toon;
    }
}
