using UnityEngine;

namespace Soul
{
    // Enabled only on the local camera while looking through the lens.
    [RequireComponent(typeof(Camera))]
    sealed class ScopeLens : MonoBehaviour
    {
        Material lens;

        void Awake()
        {
            lens = new Material(Resources.Load<Shader>("ScopeLens"));
            lens.SetFloat("_Radius", (float)Trial.LensRadius);
        }

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            Graphics.Blit(source, destination, lens);
        }

        void OnDestroy() => Destroy(lens);
    }
}
