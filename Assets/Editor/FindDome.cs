using UnityEngine;
using UnityEditor;

public class FindDome
{
    public static void Run()
    {
        MeshRenderer[] renderers = Object.FindObjectsOfType<MeshRenderer>();
        foreach (var r in renderers)
        {
            if (r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name.Contains("ForcefieldRipple"))
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                string meshName = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "None";
                Debug.Log($"FOUND DOME: {r.name}, Mesh: {meshName}, Scale: {r.transform.lossyScale}, Pos: {r.transform.position}");
            }
        }
    }
}
