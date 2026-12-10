using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Can run from the menu or in an isolated Unity batch project.
public static class TapeSurfaceRegression
{
    static StringBuilder report;
    static int cases, rejected;
    [MenuItem("Tape/运行贴合回归检查")]
    public static void Run()
    {
        report = new StringBuilder(); cases = rejected = 0;
        try
        {
            TestBox();
            TestPlacementAndDetach();
            Mesh rock = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Meshes/DemoTarget_Irregular.asset");
            if (rock == null) throw new Exception("Missing demo rock mesh");
            GameObject go = new GameObject("RegressionRock");
            try
            {
                var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = rock; mc.convex = false;
                go.transform.position = new Vector3(0.3f, 0.1f, -0.2f);
                go.transform.localScale = new Vector3(1.1f, 0.82f, 1f);
                Physics.SyncTransforms();
                Vector3[] dirs = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back,
                    new Vector3(0.7f,0.7f,0.2f).normalized };
                foreach (Vector3 dir in dirs)
                {
                    RaycastHit hit;
                    if (!mc.Raycast(new Ray(mc.bounds.center + dir * 2f, -dir), out hit, 4f)) throw new Exception("Anchor ray missed");
                    foreach (float angle in new [] { 0f, 30f, 75f })
                    {
                        Vector3 hint = Vector3.ProjectOnPlane(Vector3.right, hit.normal);
                        if (hint.sqrMagnitude < 1e-5f) hint = Vector3.ProjectOnPlane(Vector3.forward, hit.normal);
                        hint = Quaternion.AngleAxis(angle, hit.normal) * hint.normalized;
                        MeshSurface surf = new MeshSurface(); surf.SetAnchor(hit.point, hit.normal);
                        surf.Setup(go.transform, hit.point, hint, 0.4f, 0.15f);
                        if (!surf.IsValid) { rejected++; report.AppendLine("REJECT " + dir + " angle=" + angle + " " + surf.FailureReason); continue; }
                        CheckGeometry(mc, surf, hit.normal);
                        if (cases == 0) TestIrregularRepaste(go, hit, hint);
                        cases++;
                    }
                }
                MeshSurface edge = new MeshSurface();
                edge.Setup(go.transform, go.transform.position + Vector3.up, Vector3.right, 4f, 2f);
                if (edge.IsValid) throw new Exception("Oversize placement should be rejected");
                report.AppendLine("PASS oversize placement rejected");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
            if (cases == 0) throw new Exception("No irregular placement was accepted");
            report.AppendLine("PASS accepted irregular cases=" + cases + ", rejected unsafe placements=" + rejected);
            report.AppendLine("Runtime geometry checks include the actual torn-end render mesh, adhesion at 0.2/0.5/1 and triangle interior samples.");
            Save(); Debug.Log(report.ToString());
        }
        catch (Exception ex) { report.AppendLine("FAIL " + ex); Save(); Debug.LogError(report.ToString()); throw; }
    }
    static void Save()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Validation"));
        Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "surface-regression.txt"), report.ToString());
    }
    static void TestBox()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            go.transform.position = new Vector3(0.7f, 0.4f, -0.3f);
            go.transform.rotation = Quaternion.Euler(21, 37, 13);
            go.transform.localScale = new Vector3(1.2f, 0.7f, 0.9f);
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 dir in dirs)
            {
                PlaneSurface surf = new PlaneSurface();
                Vector3 point = go.transform.TransformPoint(dir * 0.5f);
                surf.Setup(go.transform, point + go.transform.TransformDirection(dir) * 0.01f,
                    go.transform.TransformDirection(dir.y != 0 ? Vector3.right : Vector3.up), 0.4f, 0.15f);
                Vector3 p, n; surf.Sample(0.5f, 0.5f, out p, out n);
                if (Vector3.Distance(p, point) > 0.0001f) throw new Exception("Scaled/rotated box anchor drift");
                if (Vector3.Dot(n, go.transform.TransformDirection(dir)) < 0.999f) throw new Exception("Box normal incorrect");
            }
            report.AppendLine("PASS rotated nonuniform box: all six faces");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }
    static void TestPlacementAndDetach()
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        GameObject tape = new GameObject("RegressionTape");
        Mesh generated = null;
        try
        {
            cube.transform.position = new Vector3(100, 100, 100);
            sphere.transform.position = new Vector3(104, 100, 100);
            tape.transform.position = new Vector3(100, 100, 101);
            var ctrl = tape.AddComponent<TapeDemoController>();
            ctrl.cubeSurface = cube.transform; ctrl.sphereSurface = sphere.transform;
            ctrl.manualTarget = true; ctrl.selectedIndex = 1;
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(TapeDemoController).GetMethod("Awake", flags).Invoke(ctrl, null);
            generated = tape.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms(); RaycastHit hit;
            if (!cube.GetComponent<Collider>().Raycast(new Ray(cube.transform.position + Vector3.forward * 2f, Vector3.back), out hit, 3f))
                throw new Exception("Placement ray missed");
            ITapeSurface preview;
            if (!ctrl.PreparePlacement(hit, 30f, out preview)) throw new Exception("Valid box preview rejected");
            ctrl.AdhereAtHit(hit, 30f);
            if (ctrl.selectedIndex != 0) throw new Exception("Clicked target did not override previous selection");
            typeof(TapeDemoController).GetMethod("TickState", flags).Invoke(ctrl, new object[] { 1f });
            ctrl.DetachTape();
            typeof(TapeDemoController).GetMethod("TickState", flags).Invoke(ctrl, new object[] { 3f });
            var tick = typeof(TapeDemoController).GetMethod("TickState", flags);
            var alphaField = typeof(TapeDemoController).GetField("alpha", flags);
            tick.Invoke(ctrl, new object[] { 0.1f });
            if ((float)alphaField.GetValue(ctrl) != 0f || !ctrl.CanDrag)
                throw new Exception("Old strip should disappear briefly after detachment");
            tick.Invoke(ctrl, new object[] { 0.3f });
            tick.Invoke(ctrl, new object[] { 0.25f });
            if ((float)alphaField.GetValue(ctrl) < 0.99f) throw new Exception("New floating strip did not become visible");
            // Exercise the ordinary button, not only Ctrl-click repositioning.
            for (int cycle = 0; cycle < 3; cycle++)
            {
                ctrl.AdhereTape();
                if (ctrl.CanDrag) throw new Exception("Ordinary paste button failed at cycle " + cycle);
                tick.Invoke(ctrl, new object[] { 1f });
                if ((float)alphaField.GetValue(ctrl) < 0.99f) throw new Exception("Repeated paste stayed invisible");
                var surface = (ITapeSurface)typeof(TapeDemoController).GetField("target", flags).GetValue(ctrl);
                Vector3 p,n; surface.Sample(0.5f,0.5f,out p,out n);
                if (Vector3.Distance(p,hit.point) > 0.001f) throw new Exception("Repeated paste lost cursor anchor");
                ctrl.DetachTape(); tick.Invoke(ctrl, new object[] { 3f });
                if (cycle < 2) { tick.Invoke(ctrl, new object[] { 0.4f }); tick.Invoke(ctrl, new object[] { 0.25f }); }
            }
            // Immediate button press during the respawn pause must also work.
            ctrl.AdhereTape();
            if (ctrl.CanDrag) throw new Exception("Paste during respawn pause was ignored");
            tick.Invoke(ctrl, new object[] { 1f });
            ctrl.AdhereAtHit(hit, 75f);
            if (ctrl.CanDrag) throw new Exception("Reposition did not start adhesion");
            tick.Invoke(ctrl, new object[] { 1f }); ctrl.DetachTape(); tick.Invoke(ctrl,new object[]{3f});
            ctrl.SetDragHint(true);
            if ((bool)typeof(TapeDemoController).GetField("placementLocked",flags).GetValue(ctrl))
                throw new Exception("Dragging failed to release previous placement");
            ctrl.SelectTarget(1); ctrl.AdhereTape();
            if (ctrl.CanDrag || ctrl.selectedIndex != 1) throw new Exception("Target switch after detach failed");
            report.AppendLine("PASS cursor target/rotation; strip respawns; 3 ordinary paste-detach cycles; immediate repaste; reposition; drag releases anchor; target switch");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(tape); UnityEngine.Object.DestroyImmediate(cube); UnityEngine.Object.DestroyImmediate(sphere);
            if (generated != null) UnityEngine.Object.DestroyImmediate(generated);
        }
    }

    static void TestIrregularRepaste(GameObject rock, RaycastHit hit, Vector3 hint)
    {
        GameObject tape = new GameObject("RegressionRepeatOnRock"); Mesh generated = null;
        try
        {
            var ctrl = tape.AddComponent<TapeDemoController>();
            ctrl.meshSurface = rock.transform; ctrl.manualTarget = true; ctrl.selectedIndex = 2;
            tape.transform.position = hit.point + hit.normal * 0.05f;
            tape.transform.rotation = Quaternion.LookRotation(hint, Vector3.Cross(hint,hit.normal));
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(TapeDemoController).GetMethod("Awake",flags).Invoke(ctrl,null);
            generated = tape.GetComponent<MeshFilter>().sharedMesh; ctrl.viewCamera = null;
            ctrl.AdhereAtHit(hit,0f);
            var tick = typeof(TapeDemoController).GetMethod("TickState",flags);
            Vector3 firstContact = Vector3.zero;
            for(int cycle=0;cycle<3;cycle++)
            {
                if(ctrl.CanDrag) throw new Exception("Irregular repaste failed " + cycle);
                tick.Invoke(ctrl,new object[]{1f});
                var surface=(ITapeSurface)typeof(TapeDemoController).GetField("target",flags).GetValue(ctrl);
                Vector3 p,n;surface.Sample(0.5f,0.5f,out p,out n);
                if (cycle == 0) firstContact = p;
                if(Vector3.Distance(p,firstContact)>0.0001f || Vector3.Distance(((MeshSurface)surface).AnchorPosition,hit.point)>0.0001f)
                    throw new Exception("Irregular repeat anchor drift at cycle " + cycle + ": " + Vector3.Distance(p,firstContact));
                ctrl.DetachTape();tick.Invoke(ctrl,new object[]{3f});
                tick.Invoke(ctrl,new object[]{0.4f});tick.Invoke(ctrl,new object[]{0.25f});
                if((float)typeof(TapeDemoController).GetField("alpha",flags).GetValue(ctrl)<0.99f)
                    throw new Exception("Irregular strip did not respawn");
                if(cycle<2)ctrl.AdhereTape();
            }
            report.AppendLine("PASS irregular target: 3 repeated paste-detach-respawn cycles preserve precise anchor");
        }
        finally { UnityEngine.Object.DestroyImmediate(tape);if(generated!=null)UnityEngine.Object.DestroyImmediate(generated); }
    }

    static void CheckGeometry(MeshCollider mc, ITapeSurface surf, Vector3 normal)
    {
        Mesh mesh = TapeStripMesh.Build(0.4f, 0.15f, 0f);
        try
        {
            Vector3[] vertices = mesh.vertices, free = new Vector3[vertices.Length], output = new Vector3[vertices.Length];
            float[] u = new float[vertices.Length], v = new float[vertices.Length], x = new float[vertices.Length];
            Vector2[] uv = mesh.uv; int[] tri = mesh.triangles;
            for (int i = 0; i < vertices.Length; i++)
            {
                u[i] = uv[i].x; v[i] = uv[i].y; x[i] = vertices[i].x;
                Vector3 p,n; surf.Sample(u[i],v[i],out p,out n);
                free[i] = p+n*(0.0008f+x[i]+0.025f+0.05f*u[i]);
            }
            foreach (float progress in new [] { 0.2f, 0.5f, 1f })
            {
                TapeDetail detail = new TapeDetail(); detail.SetDefaults(); detail.amount = progress;
                TapeShape.Apply(mesh, Matrix4x4.identity, surf, free, u,v,x,output,
                    0.0008f,0.16f,progress,0,0,0.4f,0.15f,0,detail);
                float worst = 1f;
                // Bottom triangles, using independent barycentric thirds rather than the solver's quarters.
                int grid = (TapeStripMesh.SegLength + 1) * (TapeStripMesh.SegWidth + 1);
                for (int t = 0; t < tri.Length; t += 3)
                {
                    if (tri[t] < grid || tri[t] >= grid * 2 || tri[t+1] < grid || tri[t+1] >= grid*2 || tri[t+2] < grid || tri[t+2] >= grid*2) continue;
                    for (int a = 0; a <= 3; a++) for (int b = 0; b <= 3-a; b++)
                    {
                        Vector3 p = output[tri[t]]*(a/3f)+output[tri[t+1]]*(b/3f)+output[tri[t+2]]*(1f-(a+b)/3f);
                        normal=(p-mc.bounds.center).normalized;
                        RaycastHit h;
                        if (!mc.Raycast(new Ray(p+normal*2f,-normal),out h,4f))
                        {
                            normal=(normal+new Vector3(0.000003f,0.000007f,0.000011f)).normalized;
                            if(!mc.Raycast(new Ray(p+normal*2f,-normal),out h,4f))throw new Exception("Final triangle leaves target");
                        }
                        worst = Mathf.Min(worst,Vector3.Dot(p-h.point,normal));
                    }
                }
                if (worst < -0.0001f) throw new Exception("Residual triangle penetration " + worst + " at progress " + progress);
                report.AppendLine("PASS contact progress="+progress+" minimum clearance mm="+(worst*1000f).ToString("F3"));
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }
}
