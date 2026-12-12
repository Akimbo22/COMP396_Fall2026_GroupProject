using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

// Visual-only. No player, enemy, damage, input or third-party dependencies.
[DisallowMultipleComponent]
public sealed class RobotLaserFX : MonoBehaviour
{
    public enum EffectMode { PlayerBolt, EnemyBeam }
    [SerializeField] private EffectMode mode = EffectMode.PlayerBolt;
    [SerializeField] private Material laserMaterial;
    [SerializeField] private Color playerColor = new Color(0.08f, 0.68f, 1f, 1f);
    [SerializeField, Min(0.05f)] private float boltLength = 0.75f;
    [SerializeField, Min(0.01f)] private float boltWidth = 0.075f;
    [SerializeField] private bool hideOriginalBulletMesh = true;
    [SerializeField] private LineRenderer enemyTracer;
    [SerializeField, Range(0, 31)] private int visualLayer = 0;

    private GameObject visuals;
    private Material activeMaterial;
    private Renderer[] hidden;
    private bool[] wasEnabled;
    private Vector3 previousPosition, flightDirection;
    private LineRenderer outer, inner, core;
    private static Mesh boltMesh;
    private static Material fallbackMaterial;
    private static readonly int TintId = Shader.PropertyToID("_Color");

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        activeMaterial = laserMaterial;
        if (activeMaterial == null || activeMaterial.shader == null || !activeMaterial.shader.isSupported)
        {
            if (fallbackMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null && shader.isSupported)
                {
                    fallbackMaterial = new Material(shader) { name = "Robot Laser Runtime Material", hideFlags = HideFlags.HideAndDontSave };
                    fallbackMaterial.color = Color.white;
                    fallbackMaterial.mainTexture = Texture2D.whiteTexture;
                }
            }
            activeMaterial = fallbackMaterial;
        }
        if (activeMaterial == null)
        {
            Debug.LogWarning("[LaserFX] No supported laser material. Original projectile visuals retained.", this);
            return;
        }
        if (mode == EffectMode.PlayerBolt) BuildBolt();
    }

    private GameObject NewVisualRoot()
    {
        // Detached world-space visual: unaffected by tiny or nonuniform bullet scales.
        var go = new GameObject("Robot Laser Visual (runtime)");
        go.layer = visualLayer;
        return go;
    }

    private void BuildBolt()
    {
        if (boltMesh == null) boltMesh = CreateBoltMesh();
        visuals = NewVisualRoot();
        previousPosition = transform.position;
        flightDirection = transform.forward;
        Color blue = playerColor;
        AddShell("Soft outer glow", boltWidth * 3.4f, boltLength * 1.05f, WithAlpha(blue, 0.11f), 0);
        AddShell("Bright colored shell", boltWidth * 1.8f, boltLength, WithAlpha(blue, 0.38f), 1);
        AddShell("Solid bright core", boltWidth, boltLength * 0.96f, WithAlpha(Color.Lerp(blue, Color.white, 0.70f), 1f), 2);
        UpdateBoltPose();
        if (!hideOriginalBulletMesh) return;
        // Only ordinary model renderers on the original bullet; no colliders or scripts are changed.
        var renderers = GetComponentsInChildren<Renderer>(true);
        hidden = System.Array.FindAll(renderers, r => r is MeshRenderer || r is SkinnedMeshRenderer);
        wasEnabled = new bool[hidden.Length];
        for (int i = 0; i < hidden.Length; i++)
        {
            wasEnabled[i] = hidden[i].enabled;
            hidden[i].enabled = false;
        }
    }

    private void AddShell(string label, float diameter, float length, Color color, int order)
    {
        GameObject go = new GameObject(label);
        go.layer = visualLayer;
        go.transform.SetParent(visuals.transform, false);
        go.transform.localScale = new Vector3(diameter, diameter, length);
        go.AddComponent<MeshFilter>().sharedMesh = boltMesh;
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = activeMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingOrder = order;
        var block = new MaterialPropertyBlock();
        block.SetColor(TintId, color);
        renderer.SetPropertyBlock(block);
    }

    private static Color WithAlpha(Color c, float alpha) { c.a = alpha; return c; }

    // Rounded 3D core, not a camera-facing ribbon: visible from either end.
    // Pure mesh geometry; no colliders are ever created.
    private static Mesh CreateBoltMesh()
    {
        const int sides = 16;
        float[] z = { -0.5f, -0.47f, -0.40f, 0.40f, 0.47f, 0.5f };
        float[] radius = { 0.001f, 0.30f, 0.50f, 0.50f, 0.30f, 0.001f };
        var vertices = new Vector3[z.Length * sides];
        var uv = new Vector2[vertices.Length];
        var colors = new Color32[vertices.Length];
        var triangles = new int[(z.Length - 1) * sides * 6];
        int t = 0;
        for (int ring = 0; ring < z.Length; ring++)
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                int v = ring * sides + i;
                vertices[v] = new Vector3(Mathf.Cos(a) * radius[ring], Mathf.Sin(a) * radius[ring], z[ring]);
                uv[v] = new Vector2(0.5f, 0.5f);
                colors[v] = new Color32(255, 255, 255, 255);
                if (ring == z.Length - 1) continue;
                int n = ring * sides + (i + 1) % sides;
                triangles[t++] = v; triangles[t++] = n; triangles[t++] = v + sides;
                triangles[t++] = n; triangles[t++] = n + sides; triangles[t++] = v + sides;
            }
        var mesh = new Mesh { name = "Robot Laser Rounded Core", hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = vertices; mesh.uv = uv; mesh.colors32 = colors; mesh.triangles = triangles;
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }

    private void UpdateBoltPose()
    {
        if (visuals == null) return;
        Vector3 position = transform.position;
        Vector3 delta = position - previousPosition;
        if (delta.sqrMagnitude > 0.000001f) flightDirection = delta.normalized;
        if (flightDirection.sqrMagnitude < 0.000001f) flightDirection = Vector3.forward;
        previousPosition = position;
        visuals.transform.SetPositionAndRotation(position - flightDirection * (boltLength * 0.40f), Quaternion.LookRotation(flightDirection));
    }

    private LineRenderer NewLine(string label, int order)
    {
        var go = new GameObject(label);
        go.layer = visualLayer;
        go.transform.SetParent(visuals.transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = activeMaterial;
        line.useWorldSpace = true;
        line.alignment = LineAlignment.View;
        line.numCapVertices = 6;
        line.numCornerVertices = 3;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sortingOrder = order;
        line.enabled = false;
        return line;
    }

    private void LateUpdate()
    {
        if (activeMaterial == null) return;
        if (mode == EffectMode.PlayerBolt) { UpdateBoltPose(); return; }
        if (enemyTracer == null)
        {
            foreach (LineRenderer line in GetComponentsInChildren<LineRenderer>(true))
                if (line.gameObject.name == "Sentinel attack telegraph") { enemyTracer = line; break; }
        }
        if (enemyTracer == null || !enemyTracer.enabled || !enemyTracer.gameObject.activeInHierarchy || enemyTracer.positionCount < 2)
        {
            SetLinesVisible(false);
            return;
        }
        if (visuals == null)
        {
            visuals = NewVisualRoot();
            outer = NewLine("Laser halo", 0);
            inner = NewLine("Laser glow", 1);
            core = NewLine("Laser bright center", 2);
        }
        // Preserve the Sentinel's gold charge warning and red attack, including pulse rings.
        MirrorLine(outer, 3.1f, 0.13f, 0f);
        MirrorLine(inner, 1.8f, 0.32f, 0f);
        MirrorLine(core, 0.38f, 0.95f, 0.72f);
        SetLinesVisible(true);
    }

    private void MirrorLine(LineRenderer destination, float scale, float alpha, float whiten)
    {
        int count = enemyTracer.positionCount;
        destination.positionCount = count;
        destination.loop = enemyTracer.loop;
        for (int i = 0; i < count; i++)
        {
            Vector3 p = enemyTracer.GetPosition(i);
            destination.SetPosition(i, enemyTracer.useWorldSpace ? p : enemyTracer.transform.TransformPoint(p));
        }
        destination.startWidth = Mathf.Max(0.005f, enemyTracer.startWidth * scale);
        destination.endWidth = Mathf.Max(0.005f, enemyTracer.endWidth * scale);
        Color a = Color.Lerp(enemyTracer.startColor, Color.white, whiten);
        Color b = Color.Lerp(enemyTracer.endColor, Color.white, whiten);
        a.a = enemyTracer.startColor.a * alpha;
        b.a = enemyTracer.endColor.a * alpha;
        destination.startColor = a; destination.endColor = b;
    }

    private void SetLinesVisible(bool visible)
    {
        if (outer != null) outer.enabled = visible;
        if (inner != null) inner.enabled = visible;
        if (core != null) core.enabled = visible;
    }

    private void OnDisable()
    {
        if (hidden != null && wasEnabled != null)
            for (int i = 0; i < hidden.Length; i++) if (hidden[i] != null) hidden[i].enabled = wasEnabled[i];
        hidden = null; wasEnabled = null;
        if (visuals != null) { visuals.SetActive(false); Destroy(visuals); }
        visuals = null; outer = null; inner = null; core = null;
    }

#if UNITY_EDITOR
    // Editor helpers are in this same file so there is nothing else to import.
    [MenuItem("Tools/Robot FPS/Laser FX/Add Blue Laser To Selected Bullet")]
    private static void SetupBlue() { SetupSelected(false); }
    [MenuItem("Tools/Robot FPS/Laser FX/Add Red Laser To Selected Enemy")]
    private static void SetupRed() { SetupSelected(true); }

    private static Material GetOrCreateMaterial()
    {
        const string folder = "Assets/RobotLaserFX_Generated";
        const string path = folder + "/RobotLaserFX.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null && existing.shader != null && existing.shader.isSupported) return existing;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null || !shader.isSupported)
        {
            Debug.LogError("[LaserFX] Unity's Sprites/Default shader is unavailable. Nothing has been changed.");
            return null;
        }
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "RobotLaserFX_Generated");
        if (existing == null)
        {
            existing = new Material(shader) { name = "RobotLaserFX" };
            AssetDatabase.CreateAsset(existing, path);
        }
        else existing.shader = shader;
        existing.color = Color.white;
        existing.mainTexture = Texture2D.whiteTexture;
        EditorUtility.SetDirty(existing);
        AssetDatabase.SaveAssets();
        return existing;
    }

    private static void SetupSelected(bool enemy)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[LaserFX] Exit Play Mode before setup."); return; }
        GameObject[] selection = Selection.gameObjects;
        if (selection.Length == 0) { Debug.LogWarning("[LaserFX] Select a bullet or enemy prefab first."); return; }
        Material material = GetOrCreateMaterial();
        if (material == null) return;
        int count = 0;
        foreach (GameObject selected in selection)
        {
            if (selected == null) continue;
            if (EditorUtility.IsPersistent(selected))
            {
                string path = AssetDatabase.GetAssetPath(selected);
                if (!path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                { Debug.LogWarning("[LaserFX] Select a .prefab, not an imported FBX model.", selected); continue; }
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (SetupObject(root, material, enemy, false))
                    { PrefabUtility.SaveAsPrefabAsset(root, path); count++; }
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            else if (SetupObject(selected, material, enemy, true))
            { EditorSceneManager.MarkSceneDirty(selected.scene); count++; }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[LaserFX] Setup complete for " + count + " selected object(s). Combat scripts unchanged.");
    }

    private static T Add<T>(GameObject go, bool undo) where T : Component
    { return undo ? Undo.AddComponent<T>(go) : go.AddComponent<T>(); }

    private static bool SetupObject(GameObject root, Material material, bool enemy, bool undo)
    {
        MonoBehaviour shooter = null;
        GameObject target = root;
        LineRenderer tracer = null;
        if (!enemy)
        {
            if (root.GetComponent<Rigidbody>() == null)
            { Debug.LogWarning("[LaserFX] Select the actual working bullet root with its Rigidbody. No changes made.", root); return false; }
        }
        else
        {
            foreach (MonoBehaviour component in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component == null) continue;
                string type = component.GetType().Name;
                if (type == "MainframeSentinel" || type == "MainframeRegularEnemy" || type == "EnemyRangedShooter")
                { shooter = component; break; }
            }
            if (shooter == null)
            { Debug.LogWarning("[LaserFX] No supported enemy shooter on selected object. No changes made.", root); return false; }
            target = shooter.gameObject;
            var serialized = new SerializedObject(shooter);
            if (shooter.GetType().Name == "EnemyRangedShooter")
            {
                SerializedProperty property = serialized.FindProperty("tracer");
                if (property == null) { Debug.LogWarning("[LaserFX] This shooter has no tracer field. No changes made.", shooter); return false; }
                tracer = property.objectReferenceValue as LineRenderer;
                if (tracer == null)
                {
                    var child = new GameObject("RobotLaserTracer");
                    if (undo) Undo.RegisterCreatedObjectUndo(child, "Add enemy laser tracer");
                    child.transform.SetParent(target.transform, false);
                    tracer = Add<LineRenderer>(child, undo);
                }
                if (undo) Undo.RecordObject(tracer, "Configure red laser tracer");
                tracer.sharedMaterial = material;
                tracer.useWorldSpace = true; tracer.positionCount = 2;
                tracer.loop = false; tracer.alignment = LineAlignment.View;
                tracer.startWidth = tracer.endWidth = 0.055f;
                tracer.startColor = tracer.endColor = new Color(1f, 0.12f, 0.08f, 1f);
                tracer.numCapVertices = 6; tracer.numCornerVertices = 3;
                tracer.shadowCastingMode = ShadowCastingMode.Off; tracer.receiveShadows = false;
                tracer.enabled = false;
                EditorUtility.SetDirty(tracer);
                PrefabUtility.RecordPrefabInstancePropertyModifications(tracer);
                property.objectReferenceValue = tracer;
                SerializedProperty duration = serialized.FindProperty("tracerDuration");
                if (duration != null) duration.floatValue = Mathf.Max(0.12f, duration.floatValue);
            }
            else
            {
                SerializedProperty beam = serialized.FindProperty("beamMaterial");
                if (beam == null) { Debug.LogWarning("[LaserFX] This Sentinel version has no beamMaterial field. No changes made.", shooter); return false; }
                beam.objectReferenceValue = material;
            }
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(shooter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(shooter);
        }
        RobotLaserFX fx = target.GetComponent<RobotLaserFX>();
        if (fx == null) fx = Add<RobotLaserFX>(target, undo);
        if (undo) Undo.RecordObject(fx, "Configure robot laser visual");
        fx.mode = enemy ? EffectMode.EnemyBeam : EffectMode.PlayerBolt;
        fx.laserMaterial = material;
        fx.enemyTracer = tracer;
        EditorUtility.SetDirty(fx);
        PrefabUtility.RecordPrefabInstancePropertyModifications(fx);
        return true;
    }
#endif
}
