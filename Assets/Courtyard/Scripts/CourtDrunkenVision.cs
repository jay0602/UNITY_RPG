using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class CourtDrunkenVision : MonoBehaviour
{
    Material blur;
    int dose;
    void Awake()
    {
        var shader=Resources.Load<Shader>("CourtDrunkenBlur");
        if(shader && shader.isSupported)blur=new Material(shader);
        enabled=false;
    }
    public void SetDose(int value)
    {
        dose=value;
        enabled=blur && dose>0;
    }
    void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        blur.SetFloat("_Strength",(float)dose/CourtSwordsman.MaxDoses);
        Graphics.Blit(source,destination,blur);
    }
    void OnDestroy(){if(blur)Destroy(blur);}
}
