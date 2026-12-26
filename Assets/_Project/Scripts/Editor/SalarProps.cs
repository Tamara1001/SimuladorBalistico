using UnityEngine;
using System;
using System.Collections.Generic;

// Generador procedural low-poly de un salar ilustrado (tipo Uyuni).
// Todas las funciones devuelven un Mesh listo para asignar a un MeshFilter.
public static class SalarProps
{
    // ---------- Paleta ----------
    public static readonly Color32 Tinta        = new Color32( 39,  48,  74, 255);
    public static readonly Color32 Sal          = new Color32(250, 249, 244, 255);
    public static readonly Color32 SalSombra    = new Color32(222, 230, 238, 255);
    public static readonly Color32 Roca         = new Color32(168, 112,  92, 255);
    public static readonly Color32 RocaClara    = new Color32(214, 160, 120, 255);
    public static readonly Color32 RocaOscura   = new Color32(120,  78,  84, 255);
    public static readonly Color32 Cactus       = new Color32( 74, 140,  86, 255);
    public static readonly Color32 CactusClaro  = new Color32(122, 178,  96, 255);
    public static readonly Color32 Flor         = new Color32(255, 199,  44, 255);
    public static readonly Color32 Rojo         = new Color32(239,  79,  74, 255);
    public static readonly Color32 Azul         = new Color32( 47, 111, 208, 255);
    public static readonly Color32 Turquesa     = new Color32( 22, 163, 148, 255);
    public static readonly Color32 Amarillo     = new Color32(255, 199,  44, 255);
    public static readonly Color32 Oxido        = new Color32(178,  84,  48, 255);
    public static readonly Color32 OxidoOscuro  = new Color32(116,  58,  50, 255);
    public static readonly Color32 Metal        = new Color32(120, 132, 150, 255);
    public static readonly Color32 Agua         = new Color32(110, 200, 205, 255);
    public static readonly Color32 AguaRosa     = new Color32(244, 166, 170, 255);
    public static readonly Color32 Rosa         = new Color32(255, 140, 150, 255);
    public static readonly Color32 Madera       = new Color32(176, 122,  78, 255);
    public static readonly Color32 Lana         = new Color32(238, 226, 205, 255);
    public static readonly Color32 LanaMarron   = new Color32(158, 112,  82, 255);

    // ============================================================
    //  BUILDER (mallas con sombreado plano y color por vértice)
    // ============================================================
    public class Builder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<int> tris = new List<int>();
        readonly List<Color32> cols = new List<Color32>();
        readonly List<Vector3> nors = new List<Vector3>();

        Matrix4x4 m = Matrix4x4.identity;   // matriz vigente
        public Matrix4x4 M
        {
            get { return m; }
            set { m = value; }
        }

        // Aplica la matriz y agrega una cara plana (respeta orden).
        void Emit(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool quad, Color32 col)
        {
            Vector3 wa = m.MultiplyPoint3x4(a);
            Vector3 wb = m.MultiplyPoint3x4(b);
            Vector3 wc = m.MultiplyPoint3x4(c);
            Vector3 wd = quad ? m.MultiplyPoint3x4(d) : Vector3.zero;

            Vector3 n = Vector3.Cross(wb - wa, wc - wa);
            if (n.sqrMagnitude < 1e-12f) n = Vector3.up;
            n = n.normalized;

            bool flip = m.determinant < 0f;
            int i0 = verts.Count;
            verts.Add(wa); cols.Add(col); nors.Add(n);
            verts.Add(flip ? wc : wb); cols.Add(col); nors.Add(n);
            verts.Add(flip ? wb : wc); cols.Add(col); nors.Add(n);
            tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);

            if (quad)
            {
                int i1 = verts.Count;
                verts.Add(wa); cols.Add(col); nors.Add(n);
                verts.Add(flip ? wd : wc); cols.Add(col); nors.Add(n);
                verts.Add(flip ? wc : wd); cols.Add(col); nors.Add(n);
                tris.Add(i1); tris.Add(i1 + 1); tris.Add(i1 + 2);
            }
        }

        // Cuadrilátero CCW visto desde afuera.
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 col)
        {
            Emit(a, b, c, d, true, col);
        }

        // Triángulo CCW visto desde afuera.
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color32 col)
        {
            Emit(a, b, c, Vector3.zero, false, col);
        }

        // Caja centrada en `centro` con el tamaño dado.
        public void Box(Vector3 centro, Vector3 tam, Color32 color, Color32? techo = null)
        {
            Color32 top = techo ?? color;
            Vector3 h = tam * 0.5f;
            Vector3 c = centro;

            Vector3 p000 = c + new Vector3(-h.x, -h.y, -h.z);
            Vector3 p100 = c + new Vector3( h.x, -h.y, -h.z);
            Vector3 p110 = c + new Vector3( h.x,  h.y, -h.z);
            Vector3 p010 = c + new Vector3(-h.x,  h.y, -h.z);
            Vector3 p001 = c + new Vector3(-h.x, -h.y,  h.z);
            Vector3 p101 = c + new Vector3( h.x, -h.y,  h.z);
            Vector3 p111 = c + new Vector3( h.x,  h.y,  h.z);
            Vector3 p011 = c + new Vector3(-h.x,  h.y,  h.z);

            // -Z
            Quad(p001, p101, p111, p011, color);
            // +Z
            Quad(p100, p000, p010, p110, color);
            // -X
            Quad(p000, p001, p011, p010, color);
            // +X
            Quad(p101, p100, p110, p111, color);
            // -Y
            Quad(p000, p100, p101, p001, color);
            // +Y
            Quad(p010, p011, p111, p110, top);
        }

        // Cilindro/cono entre dos puntos.
        public void Cylinder(Vector3 desde, Vector3 hasta, float r0, float r1, int lados, Color32 color, bool tapas = true)
        {
            if (lados < 3) lados = 3;
            Vector3 eje = hasta - desde;
            float largo = eje.magnitude;
            if (largo < 1e-5f) return;
            Vector3 n = eje / largo;

            Vector3 up = Mathf.Abs(Vector3.Dot(n, Vector3.up)) > 0.99f ? Vector3.right : Vector3.up;
            Vector3 t1 = Vector3.Cross(n, up).normalized;
            Vector3 t2 = Vector3.Cross(n, t1);

            // Vértices del anillo inferior y superior.
            Vector3[] ab = new Vector3[lados];
            Vector3[] at = new Vector3[lados];
            for (int i = 0; i < lados; i++)
            {
                float a = (i / (float)lados) * Mathf.PI * 2f;
                Vector3 dir = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
                ab[i] = desde + dir * r0;
                at[i] = hasta + dir * r1;
            }

            // Laterales (CCW visto desde afuera).
            for (int i = 0; i < lados; i++)
            {
                int j = (i + 1) % lados;
                if (r0 > 1e-5f && r1 > 1e-5f)
                    Quad(ab[i], ab[j], at[j], at[i], color);
                else if (r0 <= 1e-5f)
                    Tri(ab[j], at[j], at[i], color);   // cono inferior
                else
                    Tri(ab[i], ab[j], at[j], color);   // cono superior
            }

            if (tapas)
            {
                if (r0 > 1e-5f)
                {
                    Vector3 cc = desde;
                    for (int i = 0; i < lados; i++)
                    {
                        int j = (i + 1) % lados;
                        Tri(cc, ab[j], ab[i], color);
                    }
                }
                if (r1 > 1e-5f)
                {
                    Vector3 cc = hasta;
                    for (int i = 0; i < lados; i++)
                    {
                        int j = (i + 1) % lados;
                        Tri(cc, at[i], at[j], color);
                    }
                }
            }
        }

        static readonly float Phi = (1f + Mathf.Sqrt(5f)) * 0.5f;
        static readonly Vector3[] Ico =
        {
            new Vector3(-1, Phi, 0), new Vector3(1, Phi, 0), new Vector3(-1, -Phi, 0), new Vector3(1, -Phi, 0),
            new Vector3(0, -1, Phi), new Vector3(0, 1, Phi), new Vector3(0, -1, -Phi), new Vector3(0, 1, -Phi),
            new Vector3(Phi, 0, -1), new Vector3(Phi, 0, 1), new Vector3(-Phi, 0, -1), new Vector3(-Phi, 0, 1),
        };
        static readonly int[] IcoCaras =
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
        };

        /// <summary>
        /// Roca o bulto: icosaedro (subdividido o no) deformado al azar, siempre igual para la misma semilla.
        /// Las caras que miran hacia arriba usan otro color y las que quedan bajo corteY no se generan.
        /// </summary>
        public void Blob(Vector3 centro, Vector3 radios, int semilla, float rugosidad, Color32 color, Color32 arriba,
                         float corteY, bool subdividir = true)
        {
            var azar     = new System.Random(semilla);
            var corridos = new Dictionary<Vector3Int, float>();
            Vector3 Punto(Vector3 unidad)
            {
                Vector3Int clave = Vector3Int.RoundToInt(unidad * 1000f); // los vértices compartidos se corren igual
                if (!corridos.TryGetValue(clave, out float largo))
                    corridos[clave] = largo = 1f + ((float)azar.NextDouble() * 2f - 1f) * rugosidad;
                return centro + Vector3.Scale(unidad * largo, radios);
            }
            void Cara(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 pa = Punto(a), pb = Punto(b), pc = Punto(c);
                if (pa.y < corteY && pb.y < corteY && pc.y < corteY) return;
                Vector3 n = Vector3.Cross(pb - pa, pc - pa);
                if (Vector3.Dot(n, (pa + pb + pc) / 3f - centro) < 0f) { (pb, pc) = (pc, pb); n = -n; }
                Tri(pa, pb, pc, n.normalized.y > 0.6f ? arriba : color);
            }
            for (int i = 0; i < IcoCaras.Length; i += 3)
            {
                Vector3 a = Ico[IcoCaras[i]].normalized, b = Ico[IcoCaras[i + 1]].normalized, c = Ico[IcoCaras[i + 2]].normalized;
                if (!subdividir) { Cara(a, b, c); continue; }
                Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                Cara(a, ab, ca); Cara(ab, b, bc); Cara(ca, bc, c); Cara(ab, bc, ca);
            }
        }

        /// <summary>Triángulo visible de los dos lados: banderas, alas y telas.</summary>
        public void Tela(Vector3 a, Vector3 b, Vector3 c, Color32 color) { Tri(a, b, c, color); Tri(a, c, b, color); }

        /// <summary>Panel visto desde arriba, sin importar el orden de los puntos.</summary>
        public void Piso(Vector3 a, Vector3 b, Vector3 c, Color32 color)
        {
            if (Vector3.Cross(b - a, c - a).y >= 0f) Tri(a, b, c, color); else Tri(a, c, b, color);
        }

        public Mesh Build(string nombre)
        {
            Mesh mesh = new Mesh();
            mesh.name = nombre;
            uint necesarios = (uint)verts.Count;
            if (necesarios > 65000u) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.SetColors(cols);
            mesh.SetNormals(nors);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    static float Entre(System.Random azar, float a, float b) => a + (float)azar.NextDouble() * (b - a);
    static Matrix4x4 En(Vector3 p, float giro, float escala = 1f) =>
        Matrix4x4.TRS(p, Quaternion.Euler(0f, giro, 0f), Vector3.one * escala);

    // ── Naturaleza ───────────────────────────────────────────────────────────────

    static void Cardon(Builder b, System.Random azar, Vector3 pie, float alto)
    {
        Color32 color = azar.NextDouble() < 0.6 ? Cactus : CactusClaro;
        float r = alto * 0.07f + 0.08f;
        b.Cylinder(pie, pie + V(0, alto, 0), r, r * 0.95f, 7, color);
        b.Cylinder(pie + V(0, alto, 0), pie + V(0, alto + r * 1.1f, 0), r * 0.95f, r * 0.25f, 7, color);
        int brazos = alto < 2.4f ? azar.Next(0, 2) : azar.Next(1, 4);
        float giro = Entre(azar, 0f, 6.28f);
        for (int i = 0; i < brazos; i++)
        {
            float a = giro + i * 2.2f, y = alto * Entre(azar, 0.35f, 0.6f), largo = r * Entre(azar, 2.4f, 3.2f), sube = alto * Entre(azar, 0.22f, 0.38f);
            Vector3 codo = pie + V(Mathf.Cos(a) * largo, y, Mathf.Sin(a) * largo);
            b.Cylinder(pie + V(0, y, 0), codo, r * 0.7f, r * 0.7f, 6, color);
            b.Cylinder(codo - V(0, r * 0.6f, 0), codo + V(0, sube, 0), r * 0.72f, r * 0.66f, 6, color);
            b.Cylinder(codo + V(0, sube, 0), codo + V(0, sube + r * 0.8f, 0), r * 0.66f, r * 0.15f, 6, color);
        }
        if (azar.NextDouble() < 0.45) b.Blob(pie + V(0, alto + r * 1.2f, 0), Vector3.one * r * 0.8f, 3, 0.1f, Flor, Flor, -99f, false);
    }

    /// <summary>Isla de roca con cardones, como las que asoman en el salar.</summary>
    public static Mesh Isla(int semilla, float radio)
    {
        var azar  = new System.Random(semilla);
        var b     = new Builder();
        var rocas = new List<(Vector3 centro, Vector3 radios)>();
        int cantidad = azar.Next(6, 9);
        for (int i = 0; i < cantidad; i++)
        {
            float a = i * 2.4f + Entre(azar, -0.4f, 0.4f), lejos = i == 0 ? 0f : radio * Entre(azar, 0.3f, 0.62f);
            float ancho = radio * (i == 0 ? 0.62f : Entre(azar, 0.26f, 0.42f));
            var centro = V(Mathf.Cos(a) * lejos, -0.3f, Mathf.Sin(a) * lejos);
            var radios = V(ancho, radio * (i == 0 ? 0.36f : Entre(azar, 0.13f, 0.27f)), ancho * Entre(azar, 0.75f, 1f));
            b.Blob(centro, radios, semilla + i * 17, 0.11f, i % 3 == 1 ? RocaOscura : Roca, RocaClara, 0f);
            rocas.Add((centro, radios));
        }
        int cactus = Mathf.RoundToInt(radio * 0.9f) + 4;
        for (int i = 0; i < cactus; i++)
        {
            float a = i * 2.4f, lejos = radio * Mathf.Sqrt((i + 0.5f) / cactus) * 0.85f, x = Mathf.Cos(a) * lejos, z = Mathf.Sin(a) * lejos, alto = -1f;
            foreach (var (c, r) in rocas)
            {
                float s = 1f - (x - c.x) * (x - c.x) / (r.x * r.x) - (z - c.z) * (z - c.z) / (r.z * r.z);
                if (s > 0f) alto = Mathf.Max(alto, c.y + Mathf.Sqrt(s) * r.y);
            }
            Cardon(b, azar, V(x, Mathf.Max(0f, alto - 0.5f), z), Entre(azar, 1.8f, 4.4f));
        }
        return b.Build("Isla" + semilla);
    }

    /// <summary>Hileras de sal rastrillada, listas para cargar.</summary>
    public static Mesh MontonesDeSal(int semilla, int filas, int columnas, float paso)
    {
        var azar = new System.Random(semilla);
        var b    = new Builder();
        for (int f = 0; f < filas; f++)
        for (int c = 0; c < columnas; c++)
        {
            Vector3 pie = V((c - (columnas - 1) * 0.5f) * paso + Entre(azar, -0.4f, 0.4f), 0f, (f - (filas - 1) * 0.5f) * paso + Entre(azar, -0.4f, 0.4f));
            float r = Entre(azar, 1.25f, 1.75f), alto = r * Entre(azar, 0.8f, 0.95f), giro = Entre(azar, 0f, 1f);
            for (int i = 0; i < 9; i++)
            {
                float a0 = giro + i * 0.698f, a1 = giro + (i + 1) * 0.698f;
                Vector3 p0 = pie + V(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r), p1 = pie + V(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
                Vector3 q0 = pie + V(Mathf.Cos(a0) * r * 0.2f, alto, Mathf.Sin(a0) * r * 0.2f), q1 = pie + V(Mathf.Cos(a1) * r * 0.2f, alto, Mathf.Sin(a1) * r * 0.2f);
                b.Quad(p1, p0, q0, q1, i % 3 == 0 ? SalSombra : Sal);
                b.Tri(q1, q0, pie + V(0, alto * 1.06f, 0), Sal);
            }
        }
        return b.Build("Montones" + semilla);
    }

    static void Flamenco(Builder b, bool comiendo)
    {
        b.Cylinder(V(0, 0, 0.07f), V(0, 0.75f, 0.05f), 0.02f, 0.025f, 4, Rosa);
        b.Cylinder(V(0.12f, 0, -0.07f), V(0, 0.75f, -0.05f), 0.02f, 0.025f, 4, Rosa);
        b.Blob(V(0, 0.92f, 0), V(0.36f, 0.22f, 0.2f), 5, 0.06f, Rosa, new Color32(255, 176, 180, 255), -99f, false);
        b.Tela(V(-0.25f, 0.98f, 0.06f), V(-0.62f, 0.86f, 0), V(-0.25f, 0.88f, -0.06f), Rojo);
        Vector3[] cuello = comiendo
            ? new[] { V(0.28f, 0.98f, 0), V(0.5f, 0.95f, 0), V(0.62f, 0.55f, 0), V(0.56f, 0.2f, 0) }
            : new[] { V(0.28f, 0.98f, 0), V(0.46f, 1.12f, 0), V(0.36f, 1.4f, 0), V(0.46f, 1.62f, 0) };
        for (int i = 0; i < 3; i++) b.Cylinder(cuello[i], cuello[i + 1], 0.05f, 0.045f, 5, Rosa);
        b.Blob(cuello[3], V(0.1f, 0.08f, 0.07f), 2, 0.05f, Rosa, Rosa, -99f, false);
        b.Cylinder(cuello[3] + V(0.06f, 0, 0), cuello[3] + V(0.2f, comiendo ? -0.1f : -0.08f, 0), 0.045f, 0.01f, 4, Tinta);
    }

    /// <summary>Laguna de color con flamencos.</summary>
    public static Mesh Laguna(int semilla, float radio)
    {
        var azar = new System.Random(semilla);
        var b    = new Builder();
        const int lados = 48;
        float Borde(int i) { float a = (i % lados) * Mathf.PI * 2f / lados; return radio * (1f + 0.16f * Mathf.Sin(a * 2f + semilla) + 0.09f * Mathf.Sin(a * 5f + 1f)); }
        Vector3 P(int i, float k, float y) { float a = (i % lados) * Mathf.PI * 2f / lados; return V(Mathf.Cos(a) * Borde(i) * k * 1.35f, y, Mathf.Sin(a) * Borde(i) * k); }
        float[] corte = { 1f, 0.92f, 0.76f, 0.55f, 0f };
        Color32[] tono = { Sal, new Color32(250, 205, 196, 255), AguaRosa, Agua };
        for (int k = 0; k < 4; k++)
        for (int i = 0; i < lados; i++)
        {
            float y = 0.03f + k * 0.008f;
            b.Piso(P(i, corte[k], y), P(i + 1, corte[k], y), P(i, corte[k + 1], y), tono[k]);
            if (k < 3) b.Piso(P(i + 1, corte[k], y), P(i + 1, corte[k + 1], y), P(i, corte[k + 1], y), tono[k]);
        }
        for (int i = 0; i < 16; i++)
        {
            float a = i * 2.4f, lejos = radio * 0.72f * Mathf.Sqrt((i + 0.5f) / 16f);
            b.M = En(V(Mathf.Cos(a) * lejos * 1.3f, 0.02f, Mathf.Sin(a) * lejos), Entre(azar, 0f, 360f), Entre(azar, 1.1f, 1.45f));
            Flamenco(b, azar.NextDouble() < 0.4);
        }
        return b.Build("Laguna" + semilla);
    }

    /// <summary>Tropilla de llamas.</summary>
    public static Mesh Llamas(int semilla, int cantidad)
    {
        var azar = new System.Random(semilla);
        var b    = new Builder();
        for (int i = 0; i < cantidad; i++)
        {
            float a = i * 2.4f, lejos = 1.8f + 5.5f * Mathf.Sqrt(i / (float)cantidad);
            b.M = En(V(Mathf.Cos(a) * lejos, 0, Mathf.Sin(a) * lejos), Entre(azar, 0f, 360f), Entre(azar, 0.95f, 1.2f));
            Color32 lana = i % 3 == 1 ? LanaMarron : Lana, cinta = i % 2 == 0 ? Rojo : Turquesa;
            foreach (float x in new[] { -0.36f, 0.36f })
            foreach (float z in new[] { -0.15f, 0.15f })
                b.Cylinder(V(x, 0, z), V(x, 0.7f, z), 0.055f, 0.09f, 5, lana);
            b.Blob(V(0, 0.9f, 0), V(0.62f, 0.34f, 0.3f), 7 + i, 0.07f, lana, lana, -99f);
            b.Cylinder(V(0.46f, 1f, 0), V(0.62f, 1.62f, 0), 0.16f, 0.11f, 6, lana);
            b.Cylinder(V(0.54f, 1.28f, 0), V(0.57f, 1.38f, 0), 0.165f, 0.16f, 6, cinta);
            b.Blob(V(0.68f, 1.7f, 0), V(0.2f, 0.14f, 0.13f), 4, 0.05f, lana, lana, -99f, false);
            b.Box(V(0.88f, 1.66f, 0), V(0.12f, 0.1f, 0.12f), Tinta);
            foreach (float z in new[] { -0.07f, 0.07f }) b.Cylinder(V(0.6f, 1.78f, z), V(0.62f, 1.98f, z * 1.2f), 0.035f, 0.005f, 4, lana);
            b.Blob(V(-0.64f, 1.02f, 0), V(0.12f, 0.12f, 0.1f), 6, 0.05f, lana, lana, -99f, false);
        }
        return b.Build("Llamas" + semilla);
    }

    /// <summary>Piedras y costras de sal sueltas, para que el suelo no quede pelado.</summary>
    public static Mesh Piedras(int semilla, int cantidad, float radioMin, float radioMax, Func<Vector2, bool> libre)
    {
        var azar = new System.Random(semilla);
        var b    = new Builder();
        for (int i = 0; i < cantidad; i++)
        {
            float a = Entre(azar, 0f, 6.2832f), lejos = Mathf.Lerp(radioMin, radioMax, Mathf.Pow((float)azar.NextDouble(), 0.8f));
            var p = new Vector2(Mathf.Cos(a) * lejos, Mathf.Sin(a) * lejos);
            if (!libre(p)) continue;
            bool roca = azar.NextDouble() < 0.35;
            int grupo = azar.Next(1, 4);
            for (int k = 0; k < grupo; k++)
            {
                float r = Entre(azar, 0.14f, 0.62f) / (1f + k * 0.5f);
                b.Blob(V(p.x + k * 0.6f, 0, p.y + Entre(azar, -0.5f, 0.5f)), V(r * 1.3f, r * (roca ? 0.9f : 0.5f), r), azar.Next(), 0.25f,
                    roca ? Roca : SalSombra, roca ? RocaClara : Sal, 0f, false);
            }
        }
        return b.Build("Piedras" + semilla);
    }

    /// <summary>Huellas de camioneta que unen los lugares.</summary>
    public static Mesh Huellas(Vector3[][] caminos)
    {
        var b = new Builder();
        var color = new Color32(214, 221, 230, 255);
        foreach (Vector3[] camino in caminos)
        {
            var puntos = new List<Vector3>();
            for (int i = 0; i < camino.Length - 1; i++)
            {
                Vector3 p0 = camino[Mathf.Max(0, i - 1)], p1 = camino[i], p2 = camino[i + 1], p3 = camino[Mathf.Min(camino.Length - 1, i + 2)];
                int tramos = Mathf.CeilToInt(Vector3.Distance(p1, p2) / 2f);
                for (int k = 0; k < tramos; k++)
                {
                    float t = k / (float)tramos;
                    puntos.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (3f * p1 - p0 - 3f * p2 + p3) * t * t * t));
                }
            }
            puntos.Add(camino[camino.Length - 1]);
            for (int i = 1; i < puntos.Count - 1; i++)
            {
                Vector3 l0 = Vector3.Cross(Vector3.up, (puntos[i] - puntos[i - 1]).normalized), l1 = Vector3.Cross(Vector3.up, (puntos[i + 1] - puntos[i]).normalized);
                foreach (float lado in new[] { -0.78f, 0.78f })
                {
                    Vector3 a = puntos[i] + l0 * (lado - 0.17f), c = puntos[i] + l0 * (lado + 0.17f), d = puntos[i + 1] + l1 * (lado - 0.17f), e = puntos[i + 1] + l1 * (lado + 0.17f);
                    a.y = c.y = d.y = e.y = 0.022f;
                    b.Piso(a, c, d, color); b.Piso(c, e, d, color);
                }
            }
        }
        return b.Build("Huellas");
    }

    // ── Construcciones ───────────────────────────────────────────────────────────

    static void Rueda(Builder b, Vector3 centro, float r)
    {
        b.Cylinder(centro - V(0, 0, 0.09f), centro + V(0, 0, 0.09f), r, r, 12, OxidoOscuro);
        b.Cylinder(centro - V(0, 0, 0.13f), centro + V(0, 0, 0.13f), r * 0.35f, r * 0.35f, 8, Metal);
    }

    /// <summary>Cementerio de trenes: locomotora y vagones oxidados sobre un tramo de vía.</summary>
    public static Mesh Tren()
    {
        var b = new Builder();
        for (float x = -19f; x <= 9f; x += 1.1f) b.Box(V(x, 0.06f, 0), V(0.35f, 0.12f, 2.5f), Madera);
        foreach (float z in new[] { -0.75f, 0.75f }) b.Box(V(-5f, 0.18f, z), V(29f, 0.13f, 0.12f), Metal);

        // Locomotora, con la trompa hacia +X.
        b.Box(V(1.6f, 1.15f, 0), V(9f, 0.35f, 1.7f), OxidoOscuro);
        b.Cylinder(V(-0.6f, 2.15f, 0), V(5.2f, 2.15f, 0), 0.88f, 0.88f, 14, Oxido);
        b.Cylinder(V(5.2f, 2.15f, 0), V(5.7f, 2.15f, 0), 0.95f, 0.8f, 14, OxidoOscuro);
        foreach (float x in new[] { 0.6f, 2.2f, 3.8f }) b.Cylinder(V(x, 2.15f, 0), V(x + 0.14f, 2.15f, 0), 0.94f, 0.94f, 14, OxidoOscuro);
        b.Cylinder(V(4.7f, 2.9f, 0), V(4.7f, 3.9f, 0), 0.22f, 0.36f, 9, OxidoOscuro);
        b.Cylinder(V(3f, 2.9f, 0), V(3f, 3.35f, 0), 0.36f, 0.24f, 9, Rojo);
        b.Cylinder(V(1.4f, 2.9f, 0), V(1.4f, 3.2f, 0), 0.3f, 0.2f, 9, Metal);
        b.Box(V(-1.8f, 2.35f, 0), V(2.2f, 2.3f, 2.1f), Oxido);
        b.Box(V(-1.8f, 3.6f, 0), V(2.7f, 0.18f, 2.5f), OxidoOscuro);
        foreach (float z in new[] { -1.06f, 1.06f }) b.Box(V(-1.8f, 2.8f, z), V(1.1f, 0.8f, 0.06f), Tinta);
        b.Box(V(6.2f, 0.75f, 0), V(0.7f, 0.7f, 1.7f), Rojo);
        foreach (float z in new[] { -0.8f, 0.8f })
        {
            foreach (float x in new[] { -1.9f, -0.2f, 1.5f }) Rueda(b, V(x, 0.92f, z), 0.68f);
            foreach (float x in new[] { 3.4f, 4.8f }) Rueda(b, V(x, 0.66f, z), 0.42f);
            b.Box(V(-0.2f, 0.92f, z * 1.2f), V(3.6f, 0.12f, 0.08f), Metal);
        }

        // Vagones tolva; el último descarriló.
        for (int i = 0; i < 2; i++)
        {
            b.M = Matrix4x4.TRS(V(-7.2f - i * 7.4f, i * 0.05f, i * 0.9f), Quaternion.Euler(i * 7f, i * 9f, 0f), Vector3.one);
            Color32 color = i == 0 ? Oxido : OxidoOscuro;
            b.Box(V(0, 1.05f, 0), V(6f, 0.25f, 1.8f), OxidoOscuro);
            foreach (float z in new[] { -0.95f, 0.95f }) b.Box(V(0, 1.85f, z), V(5.8f, 1.4f, 0.1f), color);
            foreach (float x in new[] { -2.85f, 2.85f }) b.Box(V(x, 1.85f, 0), V(0.1f, 1.4f, 1.9f), color);
            for (float x = -2.4f; x < 2.5f; x += 1.2f) foreach (float z in new[] { -1.03f, 1.03f }) b.Box(V(x, 1.85f, z), V(0.12f, 1.4f, 0.08f), OxidoOscuro);
            b.Blob(V(0, 1.7f, 0), V(2.7f, 0.95f, 0.88f), 9 + i, 0.08f, SalSombra, Sal, 1.7f);
            foreach (float x in new[] { -2f, 2f }) foreach (float z in new[] { -0.8f, 0.8f }) Rueda(b, V(x, 0.62f, z), 0.4f);
        }
        return b.Build("Tren");
    }

    /// <summary>Hotel de bloques de sal, con techo de paja y banderas.</summary>
    public static Mesh HotelDeSal()
    {
        var b = new Builder();
        for (int h = 0; h < 6; h++) b.Box(V(0, 0.3f + h * 0.6f, 0), V(14f - (h % 2) * 0.12f, 0.58f, 8f - (h % 2) * 0.12f), h % 2 == 0 ? Sal : SalSombra);
        var paja = new Color32(222, 178, 96, 255); var pajaOscura = new Color32(190, 142, 74, 255);
        b.Quad(V(7.6f, 3.5f, -4.7f), V(-7.6f, 3.5f, -4.7f), V(-7.6f, 5.6f, 0), V(7.6f, 5.6f, 0), paja);
        b.Quad(V(-7.6f, 3.5f, 4.7f), V(7.6f, 3.5f, 4.7f), V(7.6f, 5.6f, 0), V(-7.6f, 5.6f, 0), paja);
        b.Quad(V(-7.6f, 3.5f, -4.7f), V(7.6f, 3.5f, -4.7f), V(7.6f, 3.5f, 4.7f), V(-7.6f, 3.5f, 4.7f), pajaOscura);
        foreach (float x in new[] { -7.5f, 7.5f }) b.Tela(V(x, 3.5f, -4.6f), V(x, 3.5f, 4.6f), V(x, 5.5f, 0), pajaOscura);
        foreach (float z in new[] { -4.02f, 4.02f })
        {
            b.Box(V(0, 1.2f, z), V(1.7f, 2.4f, 0.14f), Turquesa); b.Box(V(0, 1.15f, z * 1.012f), V(1.25f, 2.1f, 0.14f), Tinta);
            foreach (float x in new[] { -4.6f, -2.6f, 2.6f, 4.6f }) { b.Box(V(x, 1.9f, z), V(1.25f, 1.15f, 0.14f), Turquesa); b.Box(V(x, 1.9f, z * 1.012f), V(0.9f, 0.8f, 0.14f), Tinta); }
        }
        Color32[] colores = { Rojo, Amarillo, Turquesa, Azul };
        for (int i = 0; i < 4; i++)
        {
            Vector3 pie = V(9.5f + i * 1.6f, 0, -3f + i * 0.4f);
            b.Cylinder(pie, pie + V(0, 5.4f, 0), 0.06f, 0.05f, 5, Tinta);
            b.Tela(pie + V(0, 5.3f, 0), pie + V(0, 4.2f, 0), pie + V(1.4f, 4.85f, 0.35f), colores[i]);
        }
        return b.Build("HotelDeSal");
    }

    public static Mesh MolinoTorre()
    {
        var b = new Builder();
        b.Cylinder(V(0, 0, 0), V(0, 0.5f, 0), 1.7f, 1.5f, 10, SalSombra);
        b.Cylinder(V(0, 0.4f, 0), V(0, 22f, 0), 0.85f, 0.42f, 10, Sal);
        b.Box(V(0, 22.2f, 0.3f), V(1f, 1f, 2.6f), Sal, SalSombra);
        return b.Build("MolinoTorre");
    }

    /// <summary>Rotor centrado en el origen; gira alrededor de Z.</summary>
    public static Mesh MolinoAspas()
    {
        var b = new Builder();
        b.Cylinder(V(0, 0, -0.7f), V(0, 0, 0.35f), 0.15f, 0.5f, 8, Rojo);
        for (int i = 0; i < 3; i++)
        {
            b.M = Matrix4x4.Rotate(Quaternion.Euler(0, 0, i * 120f));
            b.Box(V(0.12f, 2.4f, 0), V(0.75f, 4.2f, 0.14f), Sal); b.Box(V(0.06f, 6f, 0), V(0.5f, 3f, 0.11f), Sal); b.Box(V(0, 8.2f, 0), V(0.34f, 1.5f, 0.09f), Rojo);
        }
        return b.Build("MolinoAspas");
    }

    public static Mesh Banderin(Color32 color)
    {
        var b = new Builder();
        b.Cylinder(V(0, 0, 0), V(0, 0.16f, 0), 0.26f, 0.18f, 8, Tinta);
        b.Cylinder(V(0, 0, 0), V(0, 2.7f, 0), 0.045f, 0.035f, 5, Tinta);
        b.Tela(V(0, 2.65f, 0), V(0, 1.95f, 0), V(1.05f, 2.3f, 0.12f), color);
        return b.Build("Banderin" + color.r);
    }

    public static Mesh Carpas()
    {
        var b = new Builder();
        Color32[] colores = { Rojo, Turquesa, Amarillo };
        for (int i = 0; i < 3; i++)
        {
            b.M = En(V(-5f + i * 5f, 0, Mathf.Abs(i - 1) * -1.6f), -24f + i * 24f);
            Color32 c = colores[i], oscuro = Color32.Lerp(c, Tinta, 0.25f);
            Vector3 a0 = V(-1.4f, 0, -1.7f), a1 = V(1.4f, 0, -1.7f), a2 = V(0, 1.9f, -1.7f), d = V(0, 0, 3.4f);
            b.Quad(a0 + d, a0, a2, a2 + d, c); b.Quad(a1, a1 + d, a2 + d, a2, c);
            b.Tela(a0, a1, a2, oscuro); b.Tela(a0 + d, a1 + d, a2 + d, oscuro);
            b.Tela(V(-0.55f, 0, -1.73f), V(0.55f, 0, -1.73f), V(0, 1.4f, -1.73f), Tinta);
        }
        b.M = Matrix4x4.identity;
        for (int i = 0; i < 6; i++) { float a = i * 1.047f; b.Blob(V(Mathf.Cos(a) * 0.7f, 0, -6f + Mathf.Sin(a) * 0.7f), Vector3.one * 0.24f, i, 0.2f, Roca, RocaClara, -1f, false); }
        b.Cylinder(V(-0.5f, 0.12f, -6.2f), V(0.5f, 0.2f, -5.8f), 0.09f, 0.09f, 6, Madera); b.Cylinder(V(-0.4f, 0.2f, -5.7f), V(0.4f, 0.12f, -6.3f), 0.09f, 0.09f, 6, Madera);
        b.Cylinder(V(0, 0.2f, -6f), V(0, 0.8f, -6f), 0.2f, 0.02f, 6, Amarillo);
        foreach (float x in new[] { -2.2f, 2.2f }) b.Box(V(x, 0.28f, -6f), V(0.7f, 0.56f, 0.7f), Madera);
        return b.Build("Carpas");
    }

    public static Mesh Contenedores()
    {
        var b = new Builder();
        void Uno(Matrix4x4 m, Color32 c)
        {
            b.M = m; Color32 oscuro = Color32.Lerp(c, Tinta, 0.3f);
            b.Box(V(0, 1.25f, 0), V(6f, 2.45f, 2.3f), c, Color32.Lerp(c, Sal, 0.35f));
            for (float x = -2.7f; x < 2.8f; x += 0.6f) foreach (float z in new[] { -1.17f, 1.17f }) b.Box(V(x, 1.25f, z), V(0.2f, 2.1f, 0.08f), oscuro);
            b.Box(V(3.02f, 1.25f, 0), V(0.06f, 2.1f, 0.06f), Tinta);
            foreach (float z in new[] { -0.5f, 0.5f }) b.Box(V(3.05f, 1.25f, z), V(0.06f, 1.9f, 0.08f), Metal);
        }
        Uno(En(V(0, 0, 0), 4f), Azul); Uno(En(V(0.4f, 2.5f, 0.1f), -5f), Rojo); Uno(En(V(1.5f, 0, 5f), 22f), Amarillo);
        b.M = Matrix4x4.identity;
        for (int i = 0; i < 5; i++) b.Cylinder(V(-5f + (i % 3) * 1f, 0, -1f - (i / 3) * 1.1f), V(-5f + (i % 3) * 1f, 1.15f, -1f - (i / 3) * 1.1f), 0.42f, 0.42f, 10, i % 2 == 0 ? Turquesa : Rojo);
        return b.Build("Contenedores");
    }

    /// <summary>Torre para mirar los tiros desde arriba.</summary>
    public static Mesh Mirador()
    {
        var b = new Builder();
        Vector3 Pata(int i, float y) { float s = Mathf.Lerp(2.1f, 1.35f, y / 6.5f); return V(i == 0 || i == 3 ? -s : s, y, i < 2 ? -s : s); }
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            b.Cylinder(Pata(i, 0), Pata(i, 6.5f), 0.13f, 0.12f, 6, Madera);
            for (int k = 0; k < 2; k++) { b.Cylinder(Pata(i, k * 3.2f), Pata(j, 3.2f + k * 3.2f), 0.06f, 0.06f, 5, Madera); b.Cylinder(Pata(i, 3.2f + k * 3.2f), Pata(j, 3.2f + k * 3.2f), 0.07f, 0.07f, 5, Madera); }
            float s = 1.75f; Vector3 e0 = V(i == 0 || i == 3 ? -s : s, 6.6f, i < 2 ? -s : s), e1 = V(j == 0 || j == 3 ? -s : s, 6.6f, j < 2 ? -s : s);
            b.Cylinder(e0, e0 + V(0, 2.5f, 0), 0.08f, 0.08f, 5, Tinta);
            foreach (float y in new[] { 0.55f, 1.05f }) b.Cylinder(e0 + V(0, y, 0), e1 + V(0, y, 0), 0.05f, 0.05f, 4, Sal);
            b.Tela(e0 * 1f + V(e0.x * 0.25f, 2.4f, e0.z * 0.25f), e1 + V(e1.x * 0.25f, 2.4f, e1.z * 0.25f), V(0, 10.6f, 0), i % 2 == 0 ? Rojo : Sal);
        }
        b.Box(V(0, 6.6f, 0), V(3.8f, 0.2f, 3.8f), Madera);
        for (int k = 0; k < 13; k++) b.Box(V(0, 0.4f + k * 0.5f, -2.3f + k * 0.045f), V(0.7f, 0.07f, 0.07f), Tinta);
        foreach (float x in new[] { -0.38f, 0.38f }) b.Cylinder(V(x, 0, -2.35f), V(x, 7.2f, -1.72f), 0.05f, 0.05f, 4, Tinta);
        return b.Build("Mirador");
    }
}
