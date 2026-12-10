using UnityEngine;

// Radial chart for closed, star-shaped irregular targets. Projects around the
// silhouette instead of rejecting steep sides. Validates the actual render triangles.
public class MeshSurface : ITapeSurface
{
    public int segU = 96, segV = 24;
    public float cacheMove = 0.001f, clearanceSafety = 1.05f, clearanceMax = 0.03f;
    public bool repairEnable = true, planarProjection = true, cellFixEnable = true, clearanceEnable = true;
    MeshCollider collider;
    Vector3 anchor, normal, lastProbe, lastHint;
    Vector3[] points;
    Vector3 chartCenter;
    Matrix4x4 lastMatrix;
    float length, width;
    bool valid, explicitAnchor;
    Vector3 requestedPoint, requestedNormal;
    int lifted;
    float maxLift, maxJump;
    public float Length { get { return length; } }
    public bool IsValid { get { return valid; } }
    public string FailureReason { get; private set; }
    public int LastPushedPoints { get { return lifted; } }
    public int LastSnappedPoints { get { return 0; } }
    public float LastMaxPush { get { return maxLift; } }
    public int LastLiftedPoints { get { return lifted; } }
    public float LastMaxLift { get { return maxLift; } }
    public float LastMaxJump { get { return maxJump; } }
    public Vector3 AnchorPosition { get { return anchor; } }
    public void SetAnchor(Vector3 p, Vector3 n)
    { requestedPoint = p; requestedNormal = n.normalized; explicitAnchor = true; valid = false; }
    public void ClearAnchor() { if (explicitAnchor) valid = false; explicitAnchor = false; }

    public void Setup(Transform root, Vector3 probe, Vector3 hint, float stripLength, float stripWidth)
    {
        MeshCollider mc = root != null ? root.GetComponentInChildren<MeshCollider>() : null;
        if (mc == null || !mc.enabled || mc.sharedMesh == null) { valid = false; return; }
        if(stripLength>mc.bounds.size.magnitude*1.4f || stripWidth>mc.bounds.size.magnitude) { valid=false;FailureReason="胶布超过目标整体尺寸";return; }
        hint.Normalize();
        // Callers can overwrite legacy resolution fields before a cached Setup.
        // Restore the topology before returning so Sample keeps the correct stride.
        segU = TapeStripMesh.SegLength; segV = TapeStripMesh.SegWidth;
        if (valid && collider == mc && lastMatrix == mc.transform.localToWorldMatrix &&
            length == stripLength && width == stripWidth &&
            (lastProbe - probe).sqrMagnitude < 1e-8f && Vector3.Dot(lastHint, hint) > 0.99999f) return;
        chartCenter = mc.bounds.center;
        valid = false; collider = mc; lastMatrix = mc.transform.localToWorldMatrix;
        lastProbe = probe; lastHint = hint; length = stripLength; width = stripWidth;
        segU = TapeStripMesh.SegLength; segV = TapeStripMesh.SegWidth;
        lifted = 0; maxLift = maxJump = 0f; FailureReason = null;
        if (explicitAnchor) { anchor = requestedPoint; normal = requestedNormal; }
        else
        {
            float best = float.MaxValue; bool found = false;
            Vector3[] dirs = { probe - mc.bounds.center, Vector3.up, Vector3.down,
                Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            foreach (Vector3 dir in dirs)
            {
                RaycastHit h;
                if (!Cast(probe, dir, out h)) continue;
                float distance = (h.point - probe).sqrMagnitude;
                if (distance >= best) continue;
                best = distance; anchor = h.point; normal = h.normal.normalized; found = true;
            }
            if (!found) { FailureReason = "找不到可贴合表面"; return; }
        }
        Vector3 tangent = Vector3.ProjectOnPlane(hint, normal);
        if (tangent.sqrMagnitude < 1e-6f) tangent = Vector3.ProjectOnPlane(Vector3.forward, normal);
        if (tangent.sqrMagnitude < 1e-6f) tangent = Vector3.ProjectOnPlane(Vector3.right, normal);
        tangent.Normalize(); Vector3 bitangent = Vector3.Cross(normal, tangent).normalized;
        points = new Vector3[(segU + 1) * (segV + 1)];
        for (int i = 0; i <= segU; i++) for (int j = 0; j <= segV; j++)
        {
            Vector3 flat = anchor + tangent * ((i / (float)segU - 0.5f) * length)
                + bitangent * ((j / (float)segV - 0.5f) * width);
            RaycastHit h;
            if (!Cast(flat, flat-chartCenter, out h) || Vector3.Dot(h.normal, (h.point-chartCenter).normalized) < 0.05f)
            { FailureReason = "超出轮廓或跨越陡壁，请移动、旋转或减小尺寸"; return; }
            points[i * (segV + 1) + j] = h.point;
        }
        for (int pass = 0; pass < 3; pass++)
        {
            float[] lift = new float[points.Length];
            for (int i = 0; i < segU; i++) for (int j = 0; j < segV; j++)
            {
                int a = i * (segV + 1) + j, b = a + 1, c = a + segV + 1, d = c + 1;
                if (!CheckTriangle(a, b, c, lift) || !CheckTriangle(b, d, c, lift)) return;
            }
            for (int k = 0; k < points.Length; k++)
            {
                if (lift[k] <= 0f) continue;
                points[k] += (points[k]-chartCenter).normalized * lift[k]; lifted++; maxLift = Mathf.Max(maxLift, lift[k]);
            }
        }
        for (int i = 0; i <= segU; i++) for (int j = 0; j <= segV; j++)
        {
            int k = i * (segV + 1) + j;
            if (i > 0) maxJump = Mathf.Max(maxJump, Vector3.Distance(points[k], points[k - segV - 1]));
            if (j > 0) maxJump = Mathf.Max(maxJump, Vector3.Distance(points[k], points[k - 1]));
        }
        valid = true;
    }
    bool CheckTriangle(int a, int b, int c, float[] lift)
    {
        float push = 0f;
        // Quarter-point barycentric lattice: checks edges and triangle interior.
        for (int i = 0; i <= 4; i++) for (int j = 0; j <= 4 - i; j++)
        {
            Vector3 p = points[a] * (i * 0.25f) + points[b] * (j * 0.25f) + points[c] * (1f - (i + j) * 0.25f);
            RaycastHit h;
            Vector3 outward=(p-chartCenter).normalized;
            if (!Cast(p, outward, out h)) { FailureReason = "表面存在孔洞，无法完整贴合"; return false; }
            push = Mathf.Max(push, Vector3.Dot(h.point - p, outward));
        }
        if (push > clearanceMax) { FailureReason = "局部凸起过陡，请调整位置或缩小胶布"; return false; }
        if (push > 0.00001f)
        {
            push = push * Mathf.Max(1.2f,clearanceSafety) + 0.0001f;
            lift[a] = Mathf.Max(lift[a], push); lift[b] = Mathf.Max(lift[b], push); lift[c] = Mathf.Max(lift[c], push);
        }
        return true;
    }
    bool Cast(Vector3 p, Vector3 outward, out RaycastHit h)
    {
        h = default(RaycastHit);
        if (outward.sqrMagnitude < 1e-8f) return false;
        outward.Normalize();
        float reach = collider.bounds.extents.magnitude + Vector3.Distance(p, collider.bounds.center) + 0.05f;
        return collider.Raycast(new Ray(p + outward * reach, -outward), out h, reach * 2f);
    }
    public float DistanceTo(Vector3 p) { return valid ? Vector3.Distance(p, anchor) : float.MaxValue; }
    public void Sample(float u, float v, out Vector3 p, out Vector3 n)
    {
        n = normal;
        if (!valid) { p = anchor; return; }
        float x = Mathf.Clamp01(u) * segU, y = Mathf.Clamp01(v) * segV;
        int i = Mathf.Min((int)x, segU - 1), j = Mathf.Min((int)y, segV - 1);
        float s = x - i, t = y - j;
        int a = i * (segV + 1) + j, b = a + 1, c = a + segV + 1, d = c + 1;
        p = s + t <= 1f ? points[a] * (1f - s - t) + points[c] * s + points[b] * t
            : points[d] * (s + t - 1f) + points[b] * (1f - s) + points[c] * (1f - t);
        n=(p-chartCenter).normalized;
    }
}
