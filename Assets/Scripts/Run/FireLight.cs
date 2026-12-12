using System.Collections.Generic;
using UnityEngine;

// 횃불·등불처럼 불이 있는 모델에 붙이는 점광원과 불 부분 발광(2026-12-12). Unity 의존 코드.
// GameRunHelper(시각 모델)와 PlayerUnit(횃불·랜턴으로 변이한 플레이어)이 모델을 만들 때 Attach를 부른다.
// 조명은 모델의 자식이라 함께 움직이고 숨는다. 깜빡임은 GameRunHelper.ShowVisuals가 프레임마다 Flicker로 맞춘다(Update 없음).
public static class FireLight
{
    private struct Spec
    {
        // 모델 좌표(크기 1 기준)에서 불의 자리
        public Vector3 Local;
        public Color Color;
        // 월드 단위 범위
        public float Range;
        public float Intensity;
        // 깜빡임 세기(0~1)
        public float Flicker;
    }

    private static readonly Color Fire = new Color(1f, 0.58f, 0.26f);
    private static readonly Color Lamp = new Color(1f, 0.76f, 0.45f);
    private static readonly Color Spirit = new Color(0.55f, 1f, 0.85f);

    private struct Entry
    {
        public Light Light;
        public float Base;
        public float Flicker;
        public float Seed;
    }

    private static readonly List<Entry> Lights = new List<Entry>();
    private static int _lastFrame = -1;

    private static bool TryGet(string key, out Spec spec)
    {
        switch (key)
        {
            // 감옥 벽 횃불(크기 0.9)과 횃불로 변이한 플레이어(크기 1.4): 불꽃이 위쪽 0.6~1.0
            case "prison_torch":
                spec = new Spec { Local = new Vector3(0.03f, 0.88f, 0.02f), Color = Fire, Range = 4.5f, Intensity = 1.6f, Flicker = 0.25f };
                return true;
            case "torch":
                spec = new Spec { Local = new Vector3(0.03f, 0.88f, 0.02f), Color = Fire, Range = 3.5f, Intensity = 1.8f, Flicker = 0.25f };
                return true;
            // 광산 갱목의 등(모델 좌표 높이 3.2~3.6, 들보 앞 -1.95), 크기 0.3
            case "mine_timber":
                spec = new Spec { Local = new Vector3(0f, 3.35f, -1.95f), Color = Lamp, Range = 3.2f, Intensity = 1.4f, Flicker = 0.08f };
                return true;
            // 불꽃(대장간 불씨, 불붙은 선로, 횃불 공격 등)
            case "forge_flame":
                spec = new Spec { Local = new Vector3(0f, 0.3f, 0f), Color = Fire, Range = 2.2f, Intensity = 0.9f, Flicker = 0.3f };
                return true;
            // 랜턴으로 변이한 플레이어: 안쪽 민트 빛
            case "lantern":
                spec = new Spec { Local = new Vector3(0f, 0.34f, 0.05f), Color = Spirit, Range = 3f, Intensity = 1.3f, Flicker = 0.05f };
                return true;
            default:
                spec = default;
                return false;
        }
    }

    // 불 부분만 빛나게 할 머티리얼 이름('|'로 여러 개)과 세기. 해당 없으면 0
    public static float Glow(string key, out string materials)
    {
        switch (key)
        {
            case "prison_torch":
            case "torch":
                materials = "cf87662|cef633f|cffa953|cfff3ad";
                return 1.6f;
            case "lantern":
                materials = "c64d9ba";
                return 1.4f;
            default:
                materials = null;
                return 0f;
        }
    }

    public static void Attach(GameObject item, string key)
    {
        if (item == null || !TryGet(key, out Spec spec)) return;

        GameObject child = new GameObject("FireLight");
        child.transform.SetParent(item.transform, false);
        child.transform.localPosition = spec.Local;
        Light light = child.AddComponent<Light>();
        light.type = LightType.Point;
        light.shadows = LightShadows.None;
        light.color = spec.Color;
        light.range = spec.Range;
        light.intensity = spec.Intensity;
        Lights.Add(new Entry { Light = light, Base = spec.Intensity, Flicker = spec.Flicker, Seed = Random.value * 100f });
    }

    // 불빛이 일렁이게 한다. 한 프레임에 한 번만 계산한다.
    public static void Flicker()
    {
        if (_lastFrame == Time.frameCount) return;

        _lastFrame = Time.frameCount;
        float time = Time.time;
        for (int i = Lights.Count - 1; i >= 0; i--)
        {
            Entry entry = Lights[i];
            if (entry.Light == null)
            {
                Lights.RemoveAt(i);
                continue;
            }

            if (!entry.Light.isActiveAndEnabled) continue;

            float noise = Mathf.PerlinNoise(entry.Seed, time * 7f);
            entry.Light.intensity = entry.Base * (1f - entry.Flicker + entry.Flicker * 2f * noise);
        }
    }
}
