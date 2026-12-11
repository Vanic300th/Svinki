using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class PigBallVisual : IDisposable
{
    private readonly Transform ball;
    private readonly Renderer coat;
    private readonly Mesh sphere;
    private readonly List<Mesh> features = new();
    private readonly MaterialPropertyBlock paint = new();
    private GameObject faceRoot;
    private long appearance = -1;
    private bool boar;
    private Material tuskPaint;

    public PigBallVisual(Transform ball)
    {
        this.ball = ball;
        coat = ball.GetComponent<Renderer>();
        var filter = ball.GetComponent<MeshFilter>();
        sphere = Object.Instantiate(filter.sharedMesh);
        sphere.name = "Pig ball coat";
        var rest = new List<Vector3>(sphere.vertexCount);
        foreach (var point in sphere.vertices) rest.Add(CoatCoordinates(point));
        sphere.SetUVs(3, rest);
        filter.sharedMesh = sphere;
    }

    public void SetVisible(bool visible)
    {
        coat.enabled = visible;
        if (faceRoot != null) faceRoot.SetActive(visible);
    }

    public void Apply(long code, bool tusks)
    {
        code = PigFace.Sanitize(code);
        if (code == appearance && boar == tusks) return;
        var prefab = Resources.Load<GameObject>("Pigs/PigAvatar");
        if (prefab == null) return;
        ClearFace();
        var model = Object.Instantiate(prefab);
        try
        {
            var pig = model.GetComponent<PigAppearance>();
            pig.Apply(code);
            if (tusks) pig.ShowTusks(true);
            var sources = pig.GetComponentsInChildren<SkinnedMeshRenderer>().Where(skin => skin.enabled).ToArray();
            var body = sources.First(skin => skin.name == "Body");
            var head = body.bones.First(b => b.name == "Head");
            float center = model.transform.InverseTransformPoint(head.position).y + .30f;
            coat.sharedMaterial = body.sharedMaterial;
            body.GetPropertyBlock(paint, 0);
            paint.SetFloat("_UseCoatMotifs", 0f);
            coat.SetPropertyBlock(paint, 0);
            new PigFaceMotion(pig.ModelRoot, ball.GetHashCode()).Apply(PigEmote.Ball, .85f, 0f, 1f, 0f, 0f);

            faceRoot = new GameObject("Pig ball details");
            faceRoot.transform.SetParent(ball, false);
            foreach (var skin in sources)
            {
                var mesh = new Mesh { name = "Ball " + skin.name };
                skin.BakeMesh(mesh);
                PlacePart(mesh, skin, model.transform, center, skin == body);
            }
            var tuskGroup = head.Find("Boar tusks");
            if (tuskGroup != null && tuskGroup.TryGetComponent<MeshFilter>(out var filter))
            {
                var tusk = Object.Instantiate(filter.sharedMesh);
                PlacePart(tusk, tuskGroup.GetComponent<Renderer>(), model.transform, center, false);
            }
            faceRoot.SetActive(coat.enabled);
            appearance = code;
            boar = tusks;
        }
        finally
        {
            model.SetActive(false);
            if (Application.isPlaying) Object.Destroy(model);
            else Object.DestroyImmediate(model);
        }
    }

    private void PlacePart(Mesh mesh, Renderer source, Transform model, float center, bool face)
    {
        Matrix4x4 toAvatar = model.worldToLocalMatrix * source.transform.localToWorldMatrix;
        Matrix4x4 normalMatrix = toAvatar.inverse.transpose;
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        for (int i = 0; i < vertices.Length; i++) vertices[i] = toAvatar.MultiplyPoint3x4(vertices[i]);
        for (int i = 0; i < normals.Length; i++) normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;

        Vector2 coatUV = Vector2.zero;
        if (face)
        {
            coatUV = PaintCoatLikeChest(mesh, vertices);
            KeepFrontOfHead(mesh, vertices, center);
        }
        if (source.name.StartsWith("Hoof_", StringComparison.Ordinal)) TuckHoof(source, vertices, normals);
        else PressOntoBall(source, vertices, normals, center);
        if (face) BlendFaceIntoCoat(mesh, vertices, normals);
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.RecalculateBounds();
        features.Add(mesh);
        AddPart(mesh, source, face, coatUV);
    }

    private Vector2 PaintCoatLikeChest(Mesh mesh, Vector3[] vertices)
    {
        var uv = mesh.uv;
        if (uv.Length != vertices.Length || uv.Length == 0) return Vector2.zero;
        var chest = new Vector3(0f, .52f, .52f);
        int nearest = 0;
        for (int i = 1; i < vertices.Length; i++)
            if ((vertices[i] - chest).sqrMagnitude < (vertices[nearest] - chest).sqrMagnitude) nearest = i;
        Vector2 coatUV = uv[nearest];
        var swatch = new Vector2[sphere.vertexCount];
        Array.Fill(swatch, coatUV);
        sphere.uv = swatch;
        return coatUV;
    }

    private static void KeepFrontOfHead(Mesh mesh, Vector3[] vertices, float center)
    {
        bool InHead(int index) => vertices[index].y > center - .36f && vertices[index].z > .18f;
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            var all = mesh.GetTriangles(sub);
            var front = new List<int>();
            for (int i = 0; i < all.Length; i += 3)
            {
                if (!InHead(all[i]) || !InHead(all[i + 1]) || !InHead(all[i + 2])) continue;
                front.Add(all[i]); front.Add(all[i + 1]); front.Add(all[i + 2]);
            }
            mesh.SetTriangles(front, sub, false);
        }
    }

    private static void TuckHoof(Renderer source, Vector3[] vertices, Vector3[] normals)
    {
        Vector3 heel = vertices.Aggregate(Vector3.zero, (sum, point) => sum + point) / vertices.Length;
        bool hand = source.name.StartsWith("Hoof_Hand_", StringComparison.Ordinal);
        float side = Mathf.Sign(heel.x);
        var position = new Vector3(side * (hand ? .335f : .155f), hand ? -.194f : -.357f, hand ? .322f : .313f);
        var roll = Quaternion.Euler(hand ? -29f : -44f, side * (hand ? -29f : 11f), side * (hand ? -24f : 3f));
        for (int i = 0; i < vertices.Length; i++) vertices[i] = position + roll * ((vertices[i] - heel) * .68f);
        for (int i = 0; i < normals.Length; i++) normals[i] = roll * normals[i];
    }

    private static void PressOntoBall(Renderer source, Vector3[] vertices, Vector3[] normals, float center)
    {
        bool brow = source.name.Contains("brow", StringComparison.OrdinalIgnoreCase);
        bool ear = source.name.StartsWith("Ear_", StringComparison.Ordinal);
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 p = vertices[i];
            float y = p.y - center;
            float lowerEdge = Mathf.SmoothStep(1f, 0f, (y + .36f) / .16f);
            float cheekEdge = Mathf.SmoothStep(0f, 1f, (Mathf.Abs(p.x) - .285f) / .125f);
            float eyePanel = Mathf.SmoothStep(0f, 1f, (y + .14f) / .17f) *
                Mathf.SmoothStep(1f, 0f, (y - .18f) / .24f) * (1f - cheekEdge);
            vertices[i] = ear
                ? new Vector3(.66f * p.x, .70f * y + .021f, .82f * p.z + .16f)
                : new Vector3(.82f * p.x, .84f * y + .04f, .82f * p.z + .103f + .144f * eyePanel - .17f * lowerEdge - .08f * cheekEdge);
            if (brow)
            {
                Vector3 raised = vertices[i];
                raised.z = Mathf.Max(raised.z, SphereDepth(raised) + .032f);
                vertices[i] = raised;
            }
        }
        for (int i = 0; i < normals.Length; i++)
            normals[i] = new Vector3(normals[i].x / (ear ? .66f : .82f), normals[i].y / (ear ? .70f : .84f), normals[i].z / .82f).normalized;
    }

    private static void BlendFaceIntoCoat(Mesh mesh, Vector3[] vertices, Vector3[] normals)
    {
        var pigment = new Color[vertices.Length];
        var rest = new List<Vector3>(vertices.Length);
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 p = vertices[i];
            float surface = SphereDepth(p);
            float blend = Mathf.SmoothStep(0f, 1f, (p.z - surface + .002f) / .094f);
            pigment[i] = new Color(1f, 1f, 1f, blend);
            Vector3 spherePoint = new Vector3(p.x, p.y, surface).normalized * .5f;
            rest.Add(CoatCoordinates(spherePoint));
            if (i < normals.Length) normals[i] = Vector3.Lerp(spherePoint.normalized, normals[i], blend).normalized;
        }
        mesh.colors = pigment;
        mesh.SetUVs(3, rest);
    }

    private void AddPart(Mesh mesh, Renderer source, bool face, Vector2 coatUV)
    {
        var part = new GameObject(source.name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(faceRoot.transform, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = part.GetComponent<MeshRenderer>();
        var materials = source.sharedMaterials;
        if (source.name == "Boar tusks" && materials.Length > 0)
        {
            tuskPaint = new Material(materials[0]);
            materials[0] = tuskPaint;
        }
        renderer.sharedMaterials = materials;
        for (int i = 0; i < materials.Length; i++)
        {
            source.GetPropertyBlock(paint, i);
            if (face)
            {
                paint.SetFloat("_UseCoatMotifs", 0f);
                paint.SetVector("_BallFaceSwatch", new Vector4(coatUV.x, coatUV.y, 1f, 0f));
            }
            renderer.SetPropertyBlock(paint, i);
        }
    }

    private static Vector3 CoatCoordinates(Vector3 point) =>
        new Vector3(point.x * 1.65f, -point.z * 1.58f, point.y * 1.5f + .70f);

    private static float SphereDepth(Vector3 p) => Mathf.Sqrt(Mathf.Max(0f, .25f - p.x * p.x - p.y * p.y));

    private void ClearFace()
    {
        if (faceRoot != null)
        {
            faceRoot.SetActive(false);
            Release(faceRoot);
        }
        foreach (var mesh in features) Release(mesh);
        features.Clear();
        Release(tuskPaint);
        tuskPaint = null;
    }

    private static void Release(Object item)
    {
        if (item == null) return;
        if (Application.isPlaying) Object.Destroy(item);
        else Object.DestroyImmediate(item);
    }

    public void Dispose()
    {
        ClearFace();
        Release(sphere);
    }
}
