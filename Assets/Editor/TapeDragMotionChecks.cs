using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class TapeDragMotionChecks
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static object Read(object o,string name){return o.GetType().GetField(name,Private).GetValue(o);}
    static void Call(object o,string name,params object[] args){o.GetType().GetMethod(name,Private|BindingFlags.Public).Invoke(o,args);}
    static void Require(bool valid,string message){if(!valid)throw new Exception(message);}
    [MenuItem("Tape/检查拖动角度与三类物体回归")]
    public static void Run()
    {
        if(EditorApplication.isPlaying){Debug.LogError("请退出 Play 后执行检查");return;}
        var report=new StringBuilder("Drag orientation checks\n");
        Scene scene=default(Scene);string clone="Assets/__TapeDragTest_"+Guid.NewGuid().ToString("N")+".unity";
        Mesh generated=null;TapeMaterialSwitcher switcher=null;
        try
        {
            Require(AssetDatabase.CopyAsset("Assets/Scenes/main.unity",clone),"Scene copy failed");
            scene=EditorSceneManager.OpenScene(clone,OpenSceneMode.Additive);
            TapeDemoController ctrl=null;
            foreach(var root in scene.GetRootGameObjects()){ctrl=root.GetComponentInChildren<TapeDemoController>();if(ctrl!=null)break;}
            Require(ctrl!=null,"Controller missing");
            switcher=ctrl.GetComponent<TapeMaterialSwitcher>();Call(switcher,"Awake");Call(ctrl,"Awake");
            generated=ctrl.GetComponent<MeshFilter>().sharedMesh;
            var drag=ctrl.GetComponent<TapeDragController>();var floater=ctrl.floatMotion;Call(drag,"Awake");
            Require(!drag.enableDragSway&&!drag.levelOnGrab,"Scene must default to stable drag");
            Quaternion baseline=Quaternion.Euler(17,38,-23);ctrl.transform.rotation=baseline;
            Call(floater,"TickFloat",0.37f);Call(floater,"TickCurl",0.1f,true);
            float tilt=floater.Tilt,weight=floater.CurlWeight;Vector3 offset=floater.WorldOffset;
            Call(drag,"BeginDragPose",Vector3.zero);
            Require(Quaternion.Angle(ctrl.transform.rotation,baseline)<0.01f,"Grab changed orientation");
            Call(ctrl,"UpdateFreePose");var before=(Vector3[])((Vector3[])Read(ctrl,"freeWorld")).Clone();
            foreach(Vector2 velocity in new[]{Vector2.zero,new Vector2(10,-10),new Vector2(-100,100),new Vector2(0.2f,0.6f)})
            {
                Call(drag,"UpdateDragRotation",velocity,0.02f);Call(floater,"TickFloat",1f);Call(floater,"TickCurl",1f,true);
                Require(Quaternion.Angle(ctrl.transform.rotation,baseline)<0.01f,"Default drag tilted");
            }
            Call(ctrl,"UpdateFreePose");var after=(Vector3[])Read(ctrl,"freeWorld");
            for(int i=0;i<before.Length;i++)Require(Vector3.Distance(before[i],after[i])<0.000001f,"Held visible geometry drifted");
            Require(floater.Tilt==tilt&&floater.CurlWeight==weight&&floater.WorldOffset==offset,"Idle float changed while held");
            Call(drag,"EndDrag");Require(!floater.IsHeld,"Float remained frozen after release");
            Require(Quaternion.Angle(ctrl.transform.rotation,baseline)<0.01f,"Stable release changed pose");
            Call(floater,"TickFloat",0.2f);Require(Mathf.Abs(floater.Tilt-tilt)>0.001f,"Idle float did not resume");
            report.AppendLine("PASS default grab/drag/release preserve orientation and visible curl; idle float pauses/resumes without rephasing");

            drag.enableDragSway=true;drag.tiltMax=3f;
            ctrl.transform.rotation=baseline;Call(drag,"BeginDragPose",Vector3.zero);
            for(int i=0;i<120;i++)Call(drag,"UpdateDragRotation",new Vector2(100,100),1f/120f);
            float angle=Quaternion.Angle(ctrl.transform.rotation,baseline);
            Require(angle>2.5f&&angle<=3.01f,"Diagonal sway exceeded total 3 degree cap");
            Quaternion released=ctrl.transform.rotation;Call(drag,"EndDrag");
            Require(Quaternion.Angle(released,ctrl.transform.rotation)<0.01f,"Release snapped to rest");
            Call(drag,"RecoverRotation",0.02f);
            float first=Quaternion.Angle(ctrl.transform.rotation,baseline);Require(first>0.1f&&first<angle,"Sway recovery not gradual");
            for(int i=0;i<120;i++)Call(drag,"RecoverRotation",1f/120f);
            Require(Quaternion.Angle(ctrl.transform.rotation,baseline)<0.02f,"Sway did not settle");
            report.AppendLine("PASS optional sway: diagonal motion capped at 3 degrees; release returns smoothly");

            Quaternion[] endings=new Quaternion[2];int[] rates={30,120};
            for(int r=0;r<rates.Length;r++)
            {
                ctrl.transform.rotation=baseline;Call(drag,"BeginDragPose",Vector3.zero);
                for(int i=0;i<rates[r];i++)Call(drag,"UpdateDragRotation",new Vector2(0.4f,-0.7f),1f/rates[r]);
                endings[r]=ctrl.transform.rotation;Call(drag,"EndDrag");
            }
            Require(Quaternion.Angle(endings[0],endings[1])<0.02f,"Sway depends on frame rate");
            ctrl.transform.rotation=baseline;Call(drag,"BeginDragPose",Vector3.zero);
            // Simulate a depth-plane adjustment with no pointer movement.
            ctrl.transform.position+=drag.cam.transform.forward*0.5f;
            Call(drag,"UpdateDragRotation",Vector2.zero,0.02f);
            Require(Quaternion.Angle(ctrl.transform.rotation,baseline)<0.01f,"Depth adjustment introduced fake rotation");
            Call(drag,"EndDrag");
            report.AppendLine("PASS 30/120 fps agree; depth-only movement does not trigger sway");

            drag.enableDragSway=false;
            for(int i=0;i<10;i++){ctrl.transform.rotation=baseline;Call(drag,"BeginDragPose",Vector3.zero);Call(drag,"EndDrag");}
            Require(Quaternion.Angle(ctrl.transform.rotation,baseline)<0.01f,"Repeated grabs accumulate drift");
            Call(drag,"BeginDragPose",Vector3.zero);Call(drag,"OnDisable");Require(!floater.IsHeld,"Disable left float frozen");
            ctrl.SelectTarget(0);Call(drag,"BeginDragPose",Vector3.zero);ctrl.AdhereTape();
            Require(!floater.IsHeld&&ctrl.IsAnimating,"Paste did not take over held strip");
            Quaternion owned=ctrl.transform.rotation;Call(drag,"RecoverRotation",1f);Require(Quaternion.Angle(owned,ctrl.transform.rotation)<0.01f,"Recovery overwrote adhesion orientation");
            report.AppendLine("PASS repeated grabs, disable and animation handoff release hold cleanly");
            Save(report);
        }
        catch(Exception e){report.AppendLine("FAIL "+e);Save(report);Debug.LogError(report.ToString());throw;}
        finally
        {
            if(switcher!=null){var m=Read(switcher,"current") as Material;if(m!=null)UnityEngine.Object.DestroyImmediate(m);}
            if(scene.IsValid())EditorSceneManager.CloseScene(scene,true);AssetDatabase.DeleteAsset(clone);
            if(generated!=null)UnityEngine.Object.DestroyImmediate(generated);
        }
        TapeAcceptanceChecks.Run();
        report.AppendLine("PASS full three-target acceptance regression (cube, sphere, irregular) also passed");Save(report);Debug.Log(report.ToString());
    }
    static void Save(StringBuilder report)
    {
        string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../Validation"));Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"drag-orientation-report.txt"),report.ToString());
    }
}
