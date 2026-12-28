using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Chickxel 엔진 가져오기 fixture: 스프라이트·프리팹·클립(탄젠트 종류, 스프라이트 바꾸기, 이벤트)·Controller를 만들고
// 클립마다 프레임마다 Unity가 샘플한 값을 expected.json으로 떨군다.
public static class Gen
{
    const string Dir = "Assets/Fix";
    const float Ppu = 16;

    static string N(float v) => v.ToString("R", CultureInfo.InvariantCulture);

    public static void Run()
    {
        EditorSettings.serializationMode = SerializationMode.ForceText;
        if (AssetDatabase.IsValidFolder(Dir)) AssetDatabase.DeleteAsset(Dir);
        AssetDatabase.CreateFolder("Assets", "Fix");

        // parts.png 16×16: 네 칸(8×8) — 칸마다 색과 왼쪽 위에 흰 점(뒤집힘·방향 확인)
        var colors = new[] { new Color32(220, 40, 40, 255), new Color32(40, 80, 220, 255), new Color32(40, 200, 80, 255), new Color32(230, 210, 40, 255) };
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int cell = (x / 8) + (y / 8) * 2;
                Color32 c = colors[cell];
                if (x % 8 == 0 && y % 8 == 7) c = new Color32(255, 255, 255, 255);
                if (x % 8 == 7 && y % 8 == 0) c = new Color32(0, 0, 0, 0); // 오른쪽 아래 한 점은 투명
                tex.SetPixel(x, y, c);
            }
        File.WriteAllBytes(Dir + "/parts.png", tex.EncodeToPNG());
        var one = new Texture2D(6, 4, TextureFormat.RGBA32, false);
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 6; x++) one.SetPixel(x, y, x == 0 && y == 3 ? new Color32(255, 255, 255, 255) : new Color32(200, 60, 200, 255));
        File.WriteAllBytes(Dir + "/single.png", one.EncodeToPNG());
        AssetDatabase.Refresh();

        var names = new[] { "p_red", "p_blue", "p_green", "p_yellow" };
        var pivots = new[] { new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(0.5f, 0f), new Vector2(0.25f, 0.75f) };
        var imp = (TextureImporter)AssetImporter.GetAtPath(Dir + "/parts.png");
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.spritePixelsPerUnit = Ppu;
        imp.filterMode = FilterMode.Point;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.mipmapEnabled = false;
        var sheet = new SpriteMetaData[4];
        for (int i = 0; i < 4; i++)
            sheet[i] = new SpriteMetaData { name = names[i], rect = new Rect((i % 2) * 8, (i / 2) * 8, 8, 8), alignment = (int)SpriteAlignment.Custom, pivot = pivots[i] };
#pragma warning disable 618
        imp.spritesheet = sheet;
#pragma warning restore 618
        imp.SaveAndReimport();

        var imp1 = (TextureImporter)AssetImporter.GetAtPath(Dir + "/single.png");
        imp1.textureType = TextureImporterType.Sprite;
        imp1.spriteImportMode = SpriteImportMode.Single;
        imp1.spritePixelsPerUnit = Ppu;
        imp1.filterMode = FilterMode.Point;
        imp1.textureCompression = TextureImporterCompression.Uncompressed;
        imp1.mipmapEnabled = false;
        var set = new TextureImporterSettings();
        imp1.ReadTextureSettings(set);
        set.spriteAlignment = (int)SpriteAlignment.Custom;
        set.spritePivot = new Vector2(0.25f, 0.75f);
        set.spriteMeshType = SpriteMeshType.FullRect;
        imp1.SetTextureSettings(set);
        imp1.SaveAndReimport();

        var sprites = new Dictionary<string, Sprite>();
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Dir + "/parts.png"))
            if (o is Sprite s) sprites[s.name] = s;
        var single = AssetDatabase.LoadAssetAtPath<Sprite>(Dir + "/single.png");
        sprites[single.name] = single;

        // ── 프리팹 ──
        var root = new GameObject("Hero");
        GameObject Child(string name, Transform parent, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (sprite != null)
            {
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = sprite;
                r.sortingOrder = order;
            }
            return go;
        }
        var body = Child("Body", root.transform, sprites["p_red"], 1);
        body.transform.localPosition = new Vector3(0.5f, 0.25f, 0);
        var arm = Child("Arm", body.transform, sprites["p_blue"], 2);
        arm.transform.localPosition = new Vector3(0.5f, 0.5f, 0);
        arm.transform.localRotation = Quaternion.Euler(0, 0, 30);
        var hand = Child("Hand", arm.transform, single, 3);
        hand.transform.localPosition = new Vector3(0.75f, -0.25f, 0);
        hand.transform.localScale = new Vector3(2, 1, 1);
        hand.GetComponent<SpriteRenderer>().color = new Color(1, 1, 1, 0.5f);
        var pivot = Child("Pivot", root.transform, null, 0);
        pivot.transform.localPosition = new Vector3(-1.5f, 1, 0);
        pivot.transform.localScale = new Vector3(1, 1.5f, 1);
        var shadow = Child("Shadow", pivot.transform, sprites["p_green"], -1);
        var mote = Child("Mote", shadow.transform, sprites["p_yellow"], 4);
        mote.transform.localPosition = new Vector3(0.25f, 1, 0);
        var spin = Child("Spin", root.transform, sprites["p_yellow"], 5);
        spin.transform.localPosition = new Vector3(2, -1, 0);
        var turn = Child("Turn", root.transform, sprites["p_green"], 6);
        turn.transform.localPosition = new Vector3(-2, -1.5f, 0);
        turn.GetComponent<SpriteRenderer>().flipX = true;
        var blink = Child("Blink", root.transform, sprites["p_blue"], 7);
        blink.transform.localPosition = new Vector3(3, 1, 0);
        blink.transform.localRotation = Quaternion.Euler(0, 0, -90);
        var fx = Child("Sparks", root.transform, null, 0);
        fx.AddComponent<ParticleSystem>();

        // ── 클립 Move(되풀이, 12fps, 1초) ──
        var move = new AnimationClip { name = "Move", frameRate = 12 };
        void Float(AnimationClip clip, string path, System.Type type, string prop, AnimationCurve curve)
            => AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, prop), curve);

        // 위치 x: 선형 → 계단 → 자동(부드럽게) → 무게 있는 자유 탄젠트
        var px = new AnimationCurve(
            new Keyframe(0, 0.5f), new Keyframe(0.25f, 2f), new Keyframe(0.5f, 1f), new Keyframe(0.75f, 1.5f, 0f, 3f, 0.3333f, 0.6f), new Keyframe(1f, 0.5f, -1f, 0f, 0.2f, 0.3333f));
        AnimationUtility.SetKeyRightTangentMode(px, 0, AnimationUtility.TangentMode.Linear);
        AnimationUtility.SetKeyLeftTangentMode(px, 1, AnimationUtility.TangentMode.Linear);
        AnimationUtility.SetKeyRightTangentMode(px, 1, AnimationUtility.TangentMode.Constant);
        AnimationUtility.SetKeyLeftTangentMode(px, 2, AnimationUtility.TangentMode.Constant);
        AnimationUtility.SetKeyRightTangentMode(px, 2, AnimationUtility.TangentMode.ClampedAuto);
        var k3 = px[3]; k3.weightedMode = WeightedMode.Both; px.MoveKey(3, k3);
        var k4 = px[4]; k4.weightedMode = WeightedMode.In; px.MoveKey(4, k4);
        Float(move, "Body", typeof(Transform), "m_LocalPosition.x", px);
        // 위치 y: 부드러운 자유 탄젠트(위로 튀었다 돌아옴 — 처음·끝 값이 같음)
        var py = new AnimationCurve(new Keyframe(0, 0.25f, 0, 4f), new Keyframe(0.5f, 0.25f, -4f, 0f), new Keyframe(1f, 0.25f, 0, 0));
        Float(move, "Body", typeof(Transform), "m_LocalPosition.y", py);
        Float(move, "Body", typeof(Transform), "m_LocalPosition.z", AnimationCurve.Constant(0, 1, 0));
        // 팔 회전 z(오일러): ease in-out 한 바퀴 넘게
        Float(move, "Body/Arm", typeof(Transform), "localEulerAnglesRaw.x", AnimationCurve.Constant(0, 1, 0));
        Float(move, "Body/Arm", typeof(Transform), "localEulerAnglesRaw.y", AnimationCurve.Constant(0, 1, 0));
        Float(move, "Body/Arm", typeof(Transform), "localEulerAnglesRaw.z", AnimationCurve.EaseInOut(0, 30, 1, 420));
        // 손 알파(부모들 알파는 1 그대로), 크기
        Float(move, "Body/Arm/Hand", typeof(SpriteRenderer), "m_Color.a", AnimationCurve.Linear(0, 0.5f, 1, 1f));
        Float(move, "Body/Arm/Hand", typeof(Transform), "m_LocalScale.x", AnimationCurve.EaseInOut(0, 2, 0.5f, 0.5f));
        Float(move, "Body/Arm/Hand", typeof(Transform), "m_LocalScale.y", AnimationCurve.Constant(0, 0.5f, 1));
        Float(move, "Body/Arm/Hand", typeof(Transform), "m_LocalScale.z", AnimationCurve.Constant(0, 0.5f, 1));
        // 깜빡임: 오브젝트 켜짐(계단), 그림자: 렌더러 켜짐
        var on = new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.25f, 0), new Keyframe(0.5f, 1), new Keyframe(0.75f, 0));
        for (int i = 0; i < on.length; i++) { AnimationUtility.SetKeyLeftTangentMode(on, i, AnimationUtility.TangentMode.Constant); AnimationUtility.SetKeyRightTangentMode(on, i, AnimationUtility.TangentMode.Constant); }
        Float(move, "Blink", typeof(GameObject), "m_IsActive", on);
        var en = new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.5f, 0), new Keyframe(10f / 12, 1));
        for (int i = 0; i < en.length; i++) { AnimationUtility.SetKeyLeftTangentMode(en, i, AnimationUtility.TangentMode.Constant); AnimationUtility.SetKeyRightTangentMode(en, i, AnimationUtility.TangentMode.Constant); }
        Float(move, "Pivot/Shadow", typeof(SpriteRenderer), "m_Enabled", en);
        // 그림자 묶음 크기(부모), 그림자 알파
        Float(move, "Pivot", typeof(Transform), "m_LocalScale.x", AnimationCurve.Linear(0, 1, 1, 2));
        Float(move, "Pivot", typeof(Transform), "m_LocalScale.y", AnimationCurve.Constant(0, 1, 1.5f));
        Float(move, "Pivot", typeof(Transform), "m_LocalScale.z", AnimationCurve.Constant(0, 1, 1));
        Float(move, "Pivot/Shadow", typeof(SpriteRenderer), "m_Color.a", AnimationCurve.Linear(0, 1, 1, 0.25f));
        // 몸 스프라이트 바꾸기(피벗이 서로 다른 칸)
        var swap = new[]
        {
            new ObjectReferenceKeyframe { time = 0, value = sprites["p_red"] },
            new ObjectReferenceKeyframe { time = 4f / 12, value = sprites["p_yellow"] },
            new ObjectReferenceKeyframe { time = 7f / 12, value = single },
            new ObjectReferenceKeyframe { time = 10f / 12, value = sprites["p_red"] },
        };
        AnimationUtility.SetObjectReferenceCurve(move, EditorCurveBinding.PPtrCurve("Body", typeof(SpriteRenderer), "m_Sprite"), swap);
        // 가져오지 않는 것: 색(틴트), 파티클
        Float(move, "Turn", typeof(SpriteRenderer), "m_Color.r", AnimationCurve.Linear(0, 1, 1, 0.5f));
        AnimationUtility.SetAnimationEvents(move, new[]
        {
            new AnimationEvent { time = 0.25f, functionName = "Step", intParameter = 3 },
            new AnimationEvent { time = 7f / 12, functionName = "Say", stringParameter = "hi there", floatParameter = 1.5f },
        });
        var settings = AnimationUtility.GetAnimationClipSettings(move);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(move, settings);
        AssetDatabase.CreateAsset(move, Dir + "/Move.anim");

        // ── 클립 Spin(한 번, 12fps, 0.5초): 쿼터니언 곡선(세 축 회전), 세 축 오일러 ──
        var spinClip = new AnimationClip { name = "Spin", frameRate = 12 };
        var qx = new AnimationCurve(); var qy = new AnimationCurve(); var qz = new AnimationCurve(); var qw = new AnimationCurve();
        for (int i = 0; i <= 6; i++)
        {
            var q = Quaternion.Euler(i * 10, i * 15, i * 40);
            qx.AddKey(i / 12f, q.x); qy.AddKey(i / 12f, q.y); qz.AddKey(i / 12f, q.z); qw.AddKey(i / 12f, q.w);
        }
        spinClip.SetCurve("Spin", typeof(Transform), "localRotation.x", qx);
        spinClip.SetCurve("Spin", typeof(Transform), "localRotation.y", qy);
        spinClip.SetCurve("Spin", typeof(Transform), "localRotation.z", qz);
        spinClip.SetCurve("Spin", typeof(Transform), "localRotation.w", qw);
        Float(spinClip, "Turn", typeof(Transform), "localEulerAnglesRaw.x", AnimationCurve.Linear(0, 0, 0.5f, 40));
        Float(spinClip, "Turn", typeof(Transform), "localEulerAnglesRaw.y", AnimationCurve.Linear(0, 0, 0.5f, -50));
        Float(spinClip, "Turn", typeof(Transform), "localEulerAnglesRaw.z", AnimationCurve.Linear(0, 0, 0.5f, 120));
        Float(spinClip, "Body", typeof(Transform), "m_LocalPosition.x", AnimationCurve.EaseInOut(0, 0.5f, 0.5f, -1f));
        Float(spinClip, "Body", typeof(Transform), "m_LocalPosition.y", AnimationCurve.Constant(0, 0.5f, 0.25f));
        Float(spinClip, "Body", typeof(Transform), "m_LocalPosition.z", AnimationCurve.Constant(0, 0.5f, 0));
        AssetDatabase.CreateAsset(spinClip, Dir + "/Spin.anim");

        // ── Controller, 프리팹 ──
        var controller = AnimatorController.CreateAnimatorControllerAtPath(Dir + "/Hero.controller");
        controller.AddMotion(move);
        controller.AddMotion(spinClip);
        root.AddComponent<Animator>().runtimeAnimatorController = controller;
        PrefabUtility.SaveAsPrefabAsset(root, Dir + "/Hero.prefab");
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // ── 기대 값: 클립마다 프레임마다 새 인스턴스에 샘플 ──
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "/Hero.prefab");
        var sb = new StringBuilder();
        sb.Append("{\n  \"ppu\": ").Append(N(Ppu)).Append(",\n  \"sprites\": [\n");
        int n = 0;
        foreach (var s in sprites.Values)
        {
            sb.Append(n++ > 0 ? ",\n" : "").Append("    {\"name\": \"").Append(s.name).Append("\", \"texture\": \"").Append(Path.GetFileName(AssetDatabase.GetAssetPath(s)))
                .Append("\", \"x\": ").Append(N(s.rect.x)).Append(", \"y\": ").Append(N(s.rect.y)).Append(", \"w\": ").Append(N(s.rect.width)).Append(", \"h\": ").Append(N(s.rect.height))
                .Append(", \"pivotX\": ").Append(N(s.pivot.x)).Append(", \"pivotY\": ").Append(N(s.pivot.y)).Append("}");
        }
        sb.Append("\n  ],\n  \"clips\": [\n");
        var clips = new[] { move, spinClip };
        for (int c = 0; c < clips.Length; c++)
        {
            var clip = clips[c];
            int frames = Mathf.RoundToInt(clip.length * clip.frameRate);
            sb.Append(c > 0 ? ",\n" : "").Append("    {\"name\": \"").Append(clip.name).Append("\", \"fps\": ").Append(N(clip.frameRate)).Append(", \"length\": ").Append(N(clip.length))
                .Append(", \"loop\": ").Append(clip.isLooping ? "true" : "false").Append(", \"frames\": [\n");
            for (int f = 0; f <= frames; f++)
            {
                var go = (GameObject)Object.Instantiate(prefab);
                go.name = prefab.name;
                clip.SampleAnimation(go, f / clip.frameRate);
                sb.Append(f > 0 ? ",\n" : "").Append("      [");
                int k = 0;
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                {
                    if (t == go.transform) continue;
                    var r = t.GetComponent<SpriteRenderer>();
                    Vector3 o = t.TransformPoint(Vector3.zero), x = t.TransformPoint(Vector3.right), y = t.TransformPoint(Vector3.up);
                    sb.Append(k++ > 0 ? ",\n       " : "").Append("{\"name\": \"").Append(t.name).Append("\", \"active\": ").Append(t.gameObject.activeInHierarchy ? "true" : "false")
                        .Append(", \"o\": [").Append(N(o.x)).Append(", ").Append(N(o.y)).Append(", ").Append(N(o.z)).Append("]")
                        .Append(", \"x\": [").Append(N(x.x)).Append(", ").Append(N(x.y)).Append(", ").Append(N(x.z)).Append("]")
                        .Append(", \"y\": [").Append(N(y.x)).Append(", ").Append(N(y.y)).Append(", ").Append(N(y.z)).Append("]");
                    if (r != null)
                        sb.Append(", \"enabled\": ").Append(r.enabled ? "true" : "false").Append(", \"alpha\": ").Append(N(r.color.a))
                            .Append(", \"sprite\": \"").Append(r.sprite != null ? r.sprite.name : "").Append("\", \"order\": ").Append(r.sortingOrder)
                            .Append(", \"flipX\": ").Append(r.flipX ? "true" : "false");
                    sb.Append("}");
                }
                sb.Append("]");
                Object.DestroyImmediate(go);
            }
            sb.Append("\n    ]}");
        }
        sb.Append("\n  ]\n}\n");
        File.WriteAllText(Dir + "/expected.json", sb.ToString());
        Debug.Log("CHICKXEL_FIXTURE_DONE");
    }
}
