using UnityEngine;

public partial class TapeDemoController
{
    bool placementLocked;
    Vector3 placementPoint, placementNormal, placementTangent;
    readonly PlaneSurface previewPlane = new PlaneSurface();
    readonly SphereSurface previewBall = new SphereSurface();
    readonly MeshSurface previewMesh = new MeshSurface();
    Vector3 lastPreviewPoint, lastPreviewNormal, lastPreviewTangent;
    Collider lastPreviewCollider;
    bool previewValid;
    ITapeSurface previewSurface;
    public string PlacementMessage { get; private set; }

    // Dragging or selecting a new target cancels reuse of the previous cursor anchor.
    void ReleasePlacement()
    {
        placementLocked = false;
        irregular.ClearAnchor();
        nextMeshRefresh = 0f;
    }

    public bool PreparePlacement(RaycastHit hit, float angle, out ITapeSurface surface)
    {
        surface = null;
        if (IsAnimating) { PlacementMessage = StateLabel + "，请等待动画结束"; return false; }
        if (!IsPasteTarget(hit.collider)) return false;
        Vector3 hint = viewCamera != null ? viewCamera.transform.right : transform.forward;
        hint = Vector3.ProjectOnPlane(hint, hit.normal);
        if (hint.sqrMagnitude < 1e-6f) hint = Vector3.ProjectOnPlane(Vector3.up, hit.normal);
        hint = Quaternion.AngleAxis(angle, hit.normal) * hint.normalized;
        if (lastPreviewCollider == hit.collider && (hit.point - lastPreviewPoint).sqrMagnitude < 1e-10f &&
            Vector3.Dot(hit.normal, lastPreviewNormal) > 0.99999f && Vector3.Dot(hint, lastPreviewTangent) > 0.99999f)
        { surface = previewSurface; return previewValid; }
        lastPreviewCollider = hit.collider; lastPreviewPoint = hit.point;
        lastPreviewNormal = hit.normal; lastPreviewTangent = hint;
        previewValid = true;
        if (BelongsTo(hit.transform, cubeSurface))
        {
            previewPlane.Setup(cubeSurface, hit.point + hit.normal * 0.0001f, hint, length, width);
            surface = previewPlane;
            Vector3 center, faceNormal; surface.Sample(0.5f, 0.5f, out center, out faceNormal);
            if (Vector3.Distance(center, hit.point) > 0.001f) previewValid = false;
            BoxCollider box = cubeSurface.GetComponent<BoxCollider>();
            if (box != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p, n; surface.Sample(i / 2, i % 2, out p, out n);
                    Vector3 q = box.transform.InverseTransformPoint(p) - box.center;
                    Vector3 half = box.size * 0.5f + Vector3.one * 0.0001f;
                    if (Mathf.Abs(q.x) > half.x || Mathf.Abs(q.y) > half.y || Mathf.Abs(q.z) > half.z) previewValid = false;
                }
            }
        }
        else if (BelongsTo(hit.transform, sphereSurface))
        { previewBall.Setup(sphereSurface, hit.point, hint, length, width); surface = previewBall; }
        else
        {
            previewMesh.SetAnchor(hit.point, hit.normal);
            previewMesh.Setup(meshSurface, hit.point, hint, length, width);
            surface = previewMesh; previewValid = previewMesh.IsValid;
        }
        previewSurface = surface;
        PlacementMessage = previewValid ? "可贴合：Ctrl + 左键确认；滚轮旋转，Shift 慢速旋转"
            : (surface == previewMesh ? previewMesh.FailureReason : "胶布尺寸超出表面，请调整方向或尺寸");
        return previewValid;
    }

    public void AdhereAtHit(RaycastHit hit, float angle)
    {
        if (IsAnimating) return;
        ITapeSurface surface;
        if (!PreparePlacement(hit, angle, out surface)) return;
        StopAutoDemo();
        if (state != State.Floating) ResetToFloating();
        placementLocked = true; placementPoint = hit.point; placementNormal = hit.normal;
        placementTangent = lastPreviewTangent;
        selectedIndex = BelongsTo(hit.transform, cubeSurface) ? 0 : BelongsTo(hit.transform, sphereSurface) ? 1 : 2;
        manualTarget = true;
        if (selectedIndex == 2) irregular.SetAnchor(hit.point, hit.normal);
        else irregular.ClearAnchor();
        transform.position = hit.point + hit.normal * 0.05f;
        transform.rotation = Quaternion.LookRotation(placementTangent, Vector3.Cross(placementTangent, hit.normal));
        suppressPastePoint = true;
        AdhereTape();
        suppressPastePoint = false;
    }
}
