using UnityEngine;

internal sealed class DrivingCityMesh : MonoBehaviour
{
    internal Mesh Mesh { private get; set; }

    private void OnDestroy()
    {
        if (Mesh != null)
            Destroy(Mesh);
    }
}
