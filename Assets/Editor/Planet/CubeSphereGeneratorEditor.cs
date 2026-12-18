using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

[CustomPropertyDrawer(typeof(PlanetNoiseLayer))]
public sealed class PlanetNoiseLayerDrawer : PropertyDrawer
{
    private static readonly string[] Common =
    {
        "noiseType",
        "fractalType",
        "frequency",
        "strength",
        "offset"
    };
    private static readonly string[] Fractal =
    {
        "octaves",
        "lacunarity",
        "gain"
    };
    private static readonly string[] Cellular =
    {
        "cellularDistance",
        "cellularReturn",
        "cellularJitter"
    };
    private static bool IsFractal(SerializedProperty property) => property.FindPropertyRelative("fractalType").enumValueIndex != 0;
    private static bool IsCellular(SerializedProperty property) => property.FindPropertyRelative("noiseType").enumValueIndex == (int)PlanetNoiseType.Cellular;
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        if (!property.isExpanded)
        {
            return 24f;
        }

        float height = 28f;
        foreach (string name in Common)
        {
            height += EditorGUI.GetPropertyHeight(property.FindPropertyRelative(name), true) + 3f;
        }

        if (IsFractal(property))
        {
            foreach (string name in Fractal)
            {
                height += EditorGUI.GetPropertyHeight(property.FindPropertyRelative(name), true) + 3f;
            }
        }

        if (IsCellular(property))
        {
            foreach (string name in Cellular)
            {
                height += EditorGUI.GetPropertyHeight(property.FindPropertyRelative(name), true) + 3f;
            }
        }

        return height;
    }

    public override void OnGUI(Rect rect, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(rect, label, property);
        float line = EditorGUIUtility.singleLineHeight;
        property.isExpanded = EditorGUI.Foldout(new Rect(rect.x, rect.y + 2, 16, line), property.isExpanded, GUIContent.none);
        SerializedProperty enabled = property.FindPropertyRelative("enabled");
        enabled.boolValue = EditorGUI.Toggle(new Rect(rect.x + 17, rect.y + 2, 20, line), enabled.boolValue);
        EditorGUI.PropertyField(new Rect(rect.x + 40, rect.y + 2, rect.width - 42, line), property.FindPropertyRelative("name"), GUIContent.none);
        if (property.isExpanded)
        {
            float y = rect.y + 28;
            foreach (string name in Common)
            {
                Draw(ref y, rect, property.FindPropertyRelative(name));
            }

            if (IsFractal(property))
            {
                foreach (string name in Fractal)
                {
                    Draw(ref y, rect, property.FindPropertyRelative(name));
                }
            }

            if (IsCellular(property))
            {
                foreach (string name in Cellular)
                {
                    Draw(ref y, rect, property.FindPropertyRelative(name));
                }
            }
        }

        EditorGUI.EndProperty();
    }

    private static void Draw(ref float y, Rect parent, SerializedProperty property)
    {
        float height = EditorGUI.GetPropertyHeight(property, true);
        EditorGUI.PropertyField(new Rect(parent.x + 8, y, parent.width - 12, height), property, true);
        y += height + 3;
    }
}

public static class PlanetNoiseEditorGUI
{
    public static ReorderableList CreateLayers(SerializedObject serialized)
    {
        var list = new ReorderableList(serialized, serialized.FindProperty("noiseLayers"), true, true, true, true);
        list.drawHeaderCallback = elementRect => EditorGUI.LabelField(elementRect, "Noise Layers");
        list.elementHeightCallback = index => EditorGUI.GetPropertyHeight(list.serializedProperty.GetArrayElementAtIndex(index), true) + 5;
        list.drawElementCallback = (elementRect, index, active, focused) =>
        {
            elementRect.y += 2;
            elementRect.height -= 4;
            EditorGUI.PropertyField(elementRect, list.serializedProperty.GetArrayElementAtIndex(index), GUIContent.none, true);
        };
        list.onAddCallback = layerList =>
        {
            int index = layerList.serializedProperty.arraySize;
            layerList.serializedProperty.InsertArrayElementAtIndex(index);
            SerializedProperty property = layerList.serializedProperty.GetArrayElementAtIndex(index);
            property.FindPropertyRelative("name").stringValue = "Noise Layer";
            property.FindPropertyRelative("enabled").boolValue = true;
            property.FindPropertyRelative("noiseType").enumValueIndex = 0;
            property.FindPropertyRelative("fractalType").enumValueIndex = 1;
            property.FindPropertyRelative("frequency").floatValue = 1.4f;
            property.FindPropertyRelative("strength").floatValue = 1f;
            property.FindPropertyRelative("offset").vector3Value = Vector3.zero;
            property.FindPropertyRelative("octaves").intValue = 4;
            property.FindPropertyRelative("lacunarity").floatValue = 2f;
            property.FindPropertyRelative("gain").floatValue = 0.4f;
            property.FindPropertyRelative("cellularDistance").enumValueIndex = 0;
            property.FindPropertyRelative("cellularReturn").enumValueIndex = 1;
            property.FindPropertyRelative("cellularJitter").floatValue = 1f;
            property.isExpanded = true;
            layerList.index = index;
        };
        return list;
    }

    public static bool Draw(SerializedObject serialized, ReorderableList layers)
    {
        EditorGUILayout.LabelField("Vertices", CubeSphereMeshBuilder.VertexCount(CubeSphereGenerator.Resolution).ToString("N0"));
        EditorGUILayout.LabelField("Triangles", CubeSphereMeshBuilder.TriangleCount(CubeSphereGenerator.Resolution).ToString("N0"));
        bool generateNew;
        using (new EditorGUILayout.HorizontalScope())
        {
            SerializedProperty seed = serialized.FindProperty("seed");
            EditorGUILayout.PropertyField(seed);
            generateNew = GUILayout.Button("Generate New", GUILayout.Width(110));
            if (generateNew)
            {
                int nextSeed;
                do
                {
                    nextSeed = SeedRandom.Next(int.MinValue, int.MaxValue);
                }
                while (nextSeed == seed.intValue);
                seed.intValue = nextSeed;
            }
        }

        EditorGUILayout.PropertyField(serialized.FindProperty("debugColors"));
        EditorGUILayout.Space();
        EditorGUILayout.PropertyField(serialized.FindProperty("enableWater"));
        using (new EditorGUI.DisabledScope(!serialized.FindProperty("enableWater").boolValue))
        {
            EditorGUILayout.PropertyField(serialized.FindProperty("waterLevel"));
            EditorGUILayout.PropertyField(serialized.FindProperty("waterMaterial"));
        }

        EditorGUILayout.Space();
        foreach (string name in new[]
        {
            "sandColor",
            "grassColor",
            "rockColor",
            "snowColor"
        }

        )
        {
            EditorGUILayout.PropertyField(serialized.FindProperty(name));
        }

        EditorGUILayout.Space();
        layers.DoLayoutList();
        return generateNew;
    }

    private static readonly System.Random SeedRandom = new System.Random();
}

[CustomEditor(typeof(CubeSphereGenerator))]
public sealed class CubeSphereGeneratorEditor : Editor
{
    private ReorderableList layers;
    private void OnEnable()
    {
        layers = PlanetNoiseEditorGUI.CreateLayers(serializedObject);
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        bool generateNew = PlanetNoiseEditorGUI.Draw(serializedObject, layers);
        bool settingsChanged = serializedObject.ApplyModifiedProperties();
        bool generatePlanet = GUILayout.Button("Generate Planet");
        CubeSphereGenerator generator = (CubeSphereGenerator)target;
        if (generateNew || generatePlanet)
        {
            generator.Generate();
        }
        else if (settingsChanged)
        {
            generator.RefreshAppearance();
        }
    }
}
