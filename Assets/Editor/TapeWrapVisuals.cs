using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
public static class TapeWrapVisuals
{
    public static void Run()
    {
        string clone="Assets/__TapeVisual_"+Guid.NewGuid().ToString("N")+".unity";
        AssetDatabase.CopyAsset("Assets/Scenes/main.unity",clone);
        Scene original=SceneManager.GetActiveScene(),scene=EditorSceneManager.OpenScene(clone,OpenSceneMode.Additive);
        foreach(GameObject root in scene.GetRootGameObjects())UnityEngine.Object.DestroyImmediate(root);
        SceneManager.SetActiveScene(scene);
        try
        {
            var camera=new GameObject("Camera").AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(0.13f,0.15f,0.18f);camera.nearClipPlane=0.01f;camera.fieldOfView=42;
            var light=new GameObject("Key").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.2f;light.transform.rotation=Quaternion.Euler(30,-140,0);
            var fill=new GameObject("Fill").AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=0.5f;fill.transform.rotation=Quaternion.Euler(-15,35,0);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(0.4f,0.4f,0.4f);
            GameObject cube=GameObject.CreatePrimitive(PrimitiveType.Cube);cube.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/DemoTarget_Cube.mat");
            var tape=new GameObject("Tape");tape.AddComponent<MeshFilter>();tape.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Tape_Stripe.mat");
            string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../Validation/wrap-visuals"));Directory.CreateDirectory(dir);
            for(int i=0;i<3;i++)
            {
                var surface=new PlaneSurface();Vector3 anchor=i==2?new Vector3(0.49f,0.49f,0.5f):new Vector3(0.49f,0,0.5f);
                surface.Setup(cube.transform,anchor+Vector3.forward*0.0001f,Quaternion.AngleAxis(i==1?90:i==2?45:0,Vector3.forward)*Vector3.right,0.4f,0.15f);
                Build(tape,surface);camera.transform.position=i==2?new Vector3(1.4f,1.5f,1.8f):new Vector3(1.5f,0.5f,1.8f);camera.transform.LookAt(Vector3.zero);
                Save(camera,Path.Combine(dir,"box-"+i+".png"));
            }
            cube.SetActive(false);
            var rock=new GameObject("Rock");var source=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Meshes/DemoTarget_Irregular.asset");rock.AddComponent<MeshFilter>().sharedMesh=source;rock.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/DemoTarget_Irregular.mat");var collider=rock.AddComponent<MeshCollider>();collider.sharedMesh=source;
            rock.transform.localScale=new Vector3(1.1f,0.82f,1f);Physics.SyncTransforms();int count=0;
            foreach(Vector3 dirn in new[]{Vector3.up,new Vector3(0.2f,1,0.4f).normalized,Vector3.forward})
            {
                RaycastHit hit;if(!collider.Raycast(new Ray(collider.bounds.center+dirn*2f,-dirn),out hit,4f))continue;
                foreach(float angle in new[]{0f,30f,75f})
                {
                    var surface=new MeshSurface();surface.SetAnchor(hit.point,hit.normal);surface.Setup(rock.transform,hit.point,Quaternion.AngleAxis(angle,hit.normal)*Vector3.right,0.4f,0.15f);if(!surface.IsValid)continue;
                    Build(tape,surface);camera.transform.position=collider.bounds.center+dirn*1.4f+Vector3.right*0.2f;camera.transform.LookAt(collider.bounds.center);light.transform.rotation=Quaternion.LookRotation(-dirn+Vector3.up*0.1f);
                    Save(camera,Path.Combine(dir,"irregular-"+count+".png"));count++;break;
                }
            }
            if(count<2)throw new Exception("Insufficient irregular visual coverage");Debug.Log("PASS wrap visuals: 3 box views, "+count+" irregular views");
        }
        finally{SceneManager.SetActiveScene(original);EditorSceneManager.CloseScene(scene,true);AssetDatabase.DeleteAsset(clone);}
    }
    static void Build(GameObject tape,ITapeSurface surface)
    {
        Mesh old=tape.GetComponent<MeshFilter>().sharedMesh;if(old!=null)UnityEngine.Object.DestroyImmediate(old);
        Mesh mesh=TapeStripMesh.Build(0.4f,0.15f,0f);Vector3[] vs=mesh.vertices,output=new Vector3[vs.Length],free=new Vector3[vs.Length];var uv=mesh.uv;float[] u=new float[vs.Length],v=new float[vs.Length],x=new float[vs.Length];
        for(int i=0;i<vs.Length;i++){u[i]=uv[i].x;v[i]=uv[i].y;x[i]=vs[i].x;}
        var detail=new TapeDetail();detail.SetDefaults();detail.amount=1;
        TapeShape.Apply(mesh,Matrix4x4.identity,surface,free,u,v,x,output,0.0008f,0.16f,1,0,0,0.4f,0.15f,0,detail);mesh.RecalculateNormals();mesh.RecalculateBounds();tape.GetComponent<MeshFilter>().sharedMesh=mesh;
    }
    static void Save(Camera camera,string path)
    {
        var rt=new RenderTexture(1000,850,24);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var image=new Texture2D(1000,850,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1000,850),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());RenderTexture.active=null;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);
    }
}
