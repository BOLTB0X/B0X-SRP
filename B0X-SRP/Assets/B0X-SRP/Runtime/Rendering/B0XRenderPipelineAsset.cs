using UnityEngine;
using UnityEngine.Rendering;

[CreateAssetMenu(
    fileName = "B0XRenderPipelineAsset",
    menuName = "B0X-SRP/Render Pipeline Asset"
)]
public class B0XRenderPipelineAsset : RenderPipelineAsset<B0XRenderPipeline>
{
    [SerializeField]
    bool
        useGPUInstancing = true,
        useSRPBatcher = true,
		useLightsPerObject = true;

    [SerializeField]
	ShadowSettings shadows = default;

    protected override RenderPipeline CreatePipeline()
    {
        return new B0XRenderPipeline(useGPUInstancing, useSRPBatcher, useLightsPerObject, shadows);
    }

    public override string renderPipelineShaderTag => "B0X-SRP";
}