using System;
using System.IO;
using BallisticSimulator.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;


/// <summary>
/// Reparte por todo el salar lo que se ve con la cámara libre: islas, salinas, laguna, trenes, molinos y
/// los banderines del campo de tiro. Guarda las mallas como assets y rearma el grupo "Salar" de la escena,
/// así que se puede repetir cuando se cambia algo.
/// </summary>
public static class SalarBuilder
{
    private const string MeshFolder   = "Assets/_Project/Models/Salar";
    private const string MaterialPath = "Assets/_Project/Materials/Mat_Station.mat";

    private static Material _material;

    [MenuItem("Tools/Ballistic Simulator/Rearmar el salar", false, 40)]
    public static void Rebuild()
    {
        _material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        Directory.CreateDirectory(MeshFolder);
        AssetDatabase.Refresh();

        Transform environment = GameObject.Find("[ENVIRONMENT]").transform;
        Transform places = Group(environment, "Salar");
        Transform flags  = Group(environment, "Banderines");
        Transform ground = Group(environment, "Suelo");

        // ── Lugares ───────────────────────────────────────────────────────────────
        Mesh islandA = Save(SalarProps.Isla(3, 14f)), islandB = Save(SalarProps.Isla(11, 10f)), islandC = Save(SalarProps.Isla(27, 17f));
        Place(places, "Isla", islandA, 95f, 52f, 20f);
        Place(places, "Isla", islandB, -58f, 50f, 80f);
        Place(places, "Isla", islandC, -78f, -64f, 0f);
        Place(places, "Isla", islandC, 150f, -62f, 130f);
        Place(places, "Isla", islandA, 34f, 98f, 200f);
        Place(places, "Isla", islandB, -112f, 6f, 40f);
        Place(places, "Isla", islandB, 60f, -118f, 300f);
        Place(places, "Isla", islandA, 205f, 20f, 90f);

        Mesh salt = Save(SalarProps.MontonesDeSal(5, 4, 6, 4.6f));
        Place(places, "Salinas", salt, 74f, -46f, 8f);
        Place(places, "Salinas", salt, -46f, 24f, 96f);

        Place(places, "Laguna", Save(SalarProps.Laguna(9, 15f)), 28f, -66f, 0f);
        Mesh llamas = Save(SalarProps.Llamas(4, 6));
        Place(places, "Llamas", llamas, 2f, -52f, 60f);
        Place(places, "Llamas", llamas, 72f, 70f, 210f);

        Place(places, "Trenes",       Save(SalarProps.Tren()),         -52f, -24f, 62f);
        Place(places, "Hotel de sal", Save(SalarProps.HotelDeSal()),   132f, 40f, 200f);
        Place(places, "Carpas",       Save(SalarProps.Carpas()),       -24f, -44f, 25f);
        Place(places, "Contenedores", Save(SalarProps.Contenedores()), -6f, 48f, 15f);
        Place(places, "Mirador",      Save(SalarProps.Mirador()),      56f, 27f, 0f);

        Mesh tower = Save(SalarProps.MolinoTorre()), blades = Save(SalarProps.MolinoAspas());
        var mills  = new[] { (168f, 88f), (196f, 74f), (222f, 98f), (120f, -118f), (152f, -132f), (-60f, 128f), (-92f, 112f) };
        for (int i = 0; i < mills.Length; i++)
        {
            Transform mill  = Place(places, "Molino", tower, mills[i].Item1, mills[i].Item2, 205f + i * 7f);
            Transform rotor = Add(mill, "Aspas", blades, new Vector3(0f, 22f, -1.2f), i * 41f);
            rotor.localRotation = Quaternion.Euler(0f, 0f, i * 41f);
            var spinner = new SerializedObject(rotor.gameObject.AddComponent<Spinner>());
            spinner.FindProperty("_degreesPerSecond").floatValue = 34f + i % 3 * 7f;
            spinner.ApplyModifiedPropertiesWithoutUndo();
        }

        // ── Campo de tiro ─────────────────────────────────────────────────────────
        var colors = new[] { SalarProps.Rojo, SalarProps.Amarillo, SalarProps.Turquesa, SalarProps.Azul };
        var pennants = Array.ConvertAll(colors, SalarProps.Banderin);
        for (int i = 0; i < pennants.Length; i++) { pennants[i].name = "Banderin" + i; pennants[i] = Save(pennants[i]); }
        for (int i = 1; i <= 15; i++)
            foreach (float side in new[] { -7.4f, 7.4f })
                Place(flags, "Banderin", pennants[i % pennants.Length], i * 10f, side, 0f);

        // ── Suelo ─────────────────────────────────────────────────────────────────
        // Junto al campo las piedras van en tramos, para poder correrlos cuando se ensancha.
        for (int i = 0; i < 6; i++)
            foreach (float side in new[] { -1f, 1f })
            {
                Mesh strip = SalarProps.Piedras(40 + i * 2 + (side > 0f ? 1 : 0), 26, 0f, 15f, p => Mathf.Abs(p.y) < 9f);
                Place(places, "Piedras", Save(strip), 8f + i * 28f, side * 23f, 0f);
            }
        Place(ground, "Piedras", Save(SalarProps.Piedras(71, 260, 40f, 120f, IsFree)), 0f, 0f, 0f);
        Place(ground, "Piedras", Save(SalarProps.Piedras(72, 260, 110f, 235f, IsFree)), 0f, 0f, 0f);

        Vector3[] Road(params float[] xz)
        {
            var points = new Vector3[xz.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector3(xz[i * 2], 0f, xz[i * 2 + 1]);
            return points;
        }
        Place(ground, "Huellas", Save(SalarProps.Huellas(new[]
        {
            Road(-6f, -12f, -20f, -26f, -30f, -36f, -44f, -40f, -70f, -44f, -100f, -30f, -120f, -10f),
            Road(-20f, -26f, -8f, -46f, 6f, -60f, 14f, -84f, 40f, -100f, 90f, -96f, 130f, -80f, 170f, -84f, 230f, -110f),
            Road(-6f, -12f, -22f, 4f, -34f, 28f, -30f, 48f, -10f, 62f, 30f, 68f, 62f, 52f, 78f, 40f, 112f, 34f, 160f, 60f, 230f, 70f),
            Road(-30f, 48f, -56f, 76f, -90f, 96f, -150f, 120f),
        })), 0f, 0f, 0f);

        EditorSceneManager.MarkSceneDirty(environment.gameObject.scene);
        AssetDatabase.SaveAssets();
    }

    // Deja libre el campo de tiro, incluso cuando está al máximo de ancho.
    private static bool IsFree(Vector2 p) => p.x < -4f || Mathf.Abs(p.y) > 42f || p.x > 190f;

    private static Transform Group(Transform parent, string name)
    {
        Transform old = parent.Find(name);
        if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    /// <summary>Guarda la malla como asset, o actualiza la que ya estaba sin romper sus referencias.</summary>
    public static Mesh Save(Mesh mesh)
    {
        string path = $"{MeshFolder}/{mesh.name}.asset";
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (saved == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        EditorUtility.CopySerialized(mesh, saved);
        return saved;
    }

    private static Transform Place(Transform parent, string name, Mesh mesh, float x, float z, float yaw)
    {
        Transform item = Add(parent, name, mesh, new Vector3(x, 0f, z), yaw);
        return item;
    }

    private static Transform Add(Transform parent, string name, Mesh mesh, Vector3 position, float yaw)
    {
        var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        item.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        item.GetComponent<MeshFilter>().sharedMesh = mesh;
        item.GetComponent<MeshRenderer>().sharedMaterial = _material;
        return item.transform;
    }
}
