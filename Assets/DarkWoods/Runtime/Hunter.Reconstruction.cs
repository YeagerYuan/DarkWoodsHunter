using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

namespace DarkWoods
{
    public partial class Hunter
    {
        internal bool Reconstructing=>recovery!=null;
        internal bool InsidePrinter=>savedTerminal && checkpoint is Pose p && (transform.position-p.position).sqrMagnitude<1f;
        ReconstructionPass recovery;
        MolecularPrinter cabin;
        MemoryTerminal savedTerminal;
        float diedAt,openedAt;
        const float BlackOut=.48f, FadeIn=.62f, DoorTime=1.07f;

        void BeginRecovery()
        {
            if(Reconstructing)return;
            CloseAllModalsForDeath();
            // Update skips Move during reconstruction. Clear the last frame consumed by
            // the weapon rigs, the body animator and the surface audio immediately.
            RestoreFlight();
            LocalMoveVelocity=carriedVelocity=surfaceVelocity=nexusPush=Vector3.zero;
            vertical=slideLean=stepLag=stepSpeed=0;
            knifeContactAt=-1f;
            footfalls=default;
            if(slideVoice)slideVoice.Stop();
            if(body)body.StopMovement();
            if(arena && arena.Whale && !arena.Whale.PortDeck && arena.Whale.Alive)arena.Whale.ResetAttacks();
            guard=false;
            ReflectingBeam=false;
            diedAt=Time.unscaledTime;
            openedAt=-1;
            respawnAt=diedAt+Mathf.Max(0,balance.死亡故障时长)+BlackOut;
            recovery=new ReconstructionPass();
            recovery.Frame(0,1,0);
            RenderPipelineManager.beginCameraRendering+=RenderRecovery;
        }
        void RenderRecovery(ScriptableRenderContext context,Camera cam)
        {
            if(!eye || !Reconstructing)return;
            // Apply once, on the last camera in the player's stack, including the wrist/weapon overlay.
            var data=eye.GetUniversalAdditionalCameraData();
            var stack=data.cameraStack;
            Camera last=eye;
            if(stack!=null)
                foreach(var overlay in stack)if(overlay && overlay.isActiveAndEnabled)last=overlay;
            if(cam==last)cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(recovery);
        }

        void AdvanceRecovery()
        {
            if(!Reconstructing)BeginRecovery();
            float now=Time.unscaledTime;
            if(openedAt<0)
            {
                float fade=Mathf.SmoothStep(0,1,1-(respawnAt-now)/BlackOut);
                recovery.Frame(now-diedAt,1,fade);
                if(now<respawnAt)return;
                Respawn();
                UpdateCameraTransform();
                openedAt=now;
                if(savedTerminal && checkpoint.HasValue)
                {
                    cabin=savedTerminal.Printer;
                    cabin.Position(checkpoint.Value);
                    cabin.Open(0);
                }
                recovery.Frame(0,0,1);
                return;
            }
            float t=now-openedAt;
            recovery.Frame(t,0,1-Mathf.SmoothStep(0,1,(t-.1f)/FadeIn));
            if(cabin)cabin.Open(Mathf.SmoothStep(0,1,(t-FadeIn)/DoorTime));
            if(t<FadeIn+(cabin?DoorTime:.1f))return;
            if(arena && arena.Whale && !arena.Whale.PortDeck && arena.Whale.Alive)arena.Whale.BeginPhase(0);
            bool spoke=cabin;
            EndRecovery();
            if(spoke && TryGetComponent<HunterHUD>(out var hud))hud.AfterPrinter();
        }

        void EndRecovery()
        {
            if(cabin)cabin.Open(1);
            cabin=null;
            if(!Reconstructing)return;
            RenderPipelineManager.beginCameraRendering-=RenderRecovery;
            recovery.Release();
            recovery=null;
        }

        sealed class ReconstructionPass : ScriptableRenderPass
        {
            readonly Material material;
            public ReconstructionPass()
            {
                renderPassEvent=RenderPassEvent.AfterRenderingPostProcessing;
                requiresIntermediateTexture=true;
                material=CoreUtils.CreateEngineMaterial(Resources.Load<Shader>("P15/Reconstruction"));
            }
            public void Frame(float seconds,float distortion,float black)=>
                material.SetVector("_Recovery",new Vector4(seconds,distortion,black,0));
            public void Release()=>CoreUtils.Destroy(material);
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer context)
            {
                var data=context.Get<UniversalResourceData>();
                if(data.isActiveTargetBackBuffer || !data.activeColorTexture.IsValid())return;
                var source=data.activeColorTexture;
                var desc=graph.GetTextureDesc(source);
                desc.name="Reconstruction";
                desc.clearBuffer=false;
                desc.depthBufferBits=0;
                desc.msaaSamples=MSAASamples.None;
                var target=graph.CreateTexture(desc);
                var parameters=new RenderGraphUtils.BlitMaterialParameters(source,target,material,0);
                graph.AddBlitPass(parameters,passName:"Reconstruction");
                data.cameraColor=target;
            }
        }
    }
}
