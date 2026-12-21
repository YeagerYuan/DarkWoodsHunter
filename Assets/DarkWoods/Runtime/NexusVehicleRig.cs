using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // A visual child of an encounter hazard. The parent owns all movement, damage and contacts.
    [DisallowMultipleComponent]
    public sealed class NexusVehicleRig : MonoBehaviour
    {
        const float FrontTeeth=42f, RearTeeth=18f, DoorAngle=64f;
        static readonly int Emission=Shader.PropertyToID("_EmissionColor");
        static readonly int BaseMapST=Shader.PropertyToID("_BaseMap_ST");

        readonly struct Joint
        {
            readonly Transform part;
            readonly Quaternion rest;
            readonly Vector3 axis;
            public Joint(Transform frame,Transform node,Vector3 direction)
            {
                part=node;
                rest=node.localRotation;
                axis=node.parent.InverseTransformDirection(frame.TransformDirection(direction));
            }
            public void Set(float degrees)
            {
                if(part)part.localRotation=Quaternion.AngleAxis(degrees,axis)*rest;
            }
        }

        Transform vehicle;
        BoxCollider contact;
        Joint[] wheels;
        Joint fork,crank,pedalL,pedalR,doorL,doorR;
        Quaternion home;
        bool bike,openL,openR;
        float radius,wheelTurns,crankTurns,steering,doorTimeL,doorTimeR,previewRemaining,speed,elapsed;
        Vector3 lastPosition,lastHeading;
        MeshRenderer chain;
        Vector4 chainST;
        MaterialPropertyBlock chainBlock,lightBlock;
        MeshRenderer[] front,rear;
        Color emission;

        // Pass an empty presentation stand. This creates only the visual model: no hazard,
        // hitbox, AI, player vehicle or automatic door action is registered.
        public static NexusVehicleRig CreateDoorPreview(Transform stand,bool blue,Material lamp=null)
        {
            if(!Application.isPlaying || !stand)return null;
            if(!lamp && TrafficNexus.Instance)lamp=blue?TrafficNexus.Instance.蓝:TrafficNexus.Instance.红;
            var rig=Attach(stand,true,blue?1:0,lamp);
            if(rig)rig.ResetForSpawn();
            return rig;
        }

        internal static NexusVehicleRig Attach(Transform vehicle,bool car,int color,Material glow)
        {
            string code=car?(color==0?"C03":"C04"):(color==0?"B03":"B04");
            var model=PortArt.Instantiate(code,vehicle);
            if(!model)return null;
            foreach(var c in model.GetComponentsInChildren<Collider>(true))c.enabled=false;
            var rig=model.gameObject.AddComponent<NexusVehicleRig>();
            if(rig.Bind(vehicle,!car,glow))return rig;
            Debug.LogWarning($"{code} 外观层级不完整，已回退到原车体。",vehicle);
            model.gameObject.SetActive(false);
            Destroy(model.gameObject);
            return null;
        }

        bool Bind(Transform parent,bool bicycle,Material glow)
        {
            var nodes=transform.GetComponentsInChildren<Transform>(true);
            var parts=new Dictionary<string,Transform>(StringComparer.Ordinal);
            var heads=new List<MeshRenderer>();
            var tails=new List<MeshRenderer>();
            foreach(var t in nodes)
            {
                string id=t.name;
                parts.TryAdd(id,t);
                bool head=id.StartsWith("Light_F",StringComparison.Ordinal);
                if(!head && !id.StartsWith("Light_R",StringComparison.Ordinal))continue;
                var lens=t.GetComponentInChildren<MeshRenderer>(true);
                if(lens)(head?heads:tails).Add(lens);
            }
            string[] names=bicycle?new[]{"Wheel_F","Wheel_R"}:new[]{"Wheel_FL","Wheel_FR","Wheel_RL","Wheel_RR"};
            string[] joints=bicycle?new[]{"Fork","Crank","Pedal_L","Pedal_R","Chain"}:new[]{"Door_L","Door_R"};
            if(heads.Count==0)return false;
            if(!glow)glow=heads[0].sharedMaterial;
            if(!glow)return false;
            foreach(var name in names)if(!parts.ContainsKey(name))return false;
            foreach(var name in joints)if(!parts.ContainsKey(name))return false;

            wheels=new Joint[names.Length];
            for(int i=0;i<wheels.Length;i++)wheels[i]=new Joint(parent,parts[names[i]],Vector3.right);
            float hub=parent.InverseTransformPoint(parts[names[0]].position).y;
            radius=hub>.15f && hub<.6f?hub:(bicycle?.38f:.34f);
            if(bicycle)
            {
                fork=new Joint(parent,parts["Fork"],Vector3.up);
                crank=new Joint(parent,parts["Crank"],Vector3.right);
                pedalL=new Joint(parent,parts["Pedal_L"],Vector3.right);
                pedalR=new Joint(parent,parts["Pedal_R"],Vector3.right);
                chain=parts["Chain"].GetComponentInChildren<MeshRenderer>(true);
                if(!chain || !chain.sharedMaterial || !chain.sharedMaterial.HasProperty("_BaseMap"))return false;
                var material=chain.sharedMaterial;
                var scale=material.GetTextureScale("_BaseMap");
                var offset=material.GetTextureOffset("_BaseMap");
                chainST=new Vector4(scale.x,scale.y,offset.x,offset.y);
                chainBlock=new MaterialPropertyBlock();
                chain.GetPropertyBlock(chainBlock);
            }
            else
            {
                doorL=new Joint(parent,parts["Door_L"],Vector3.up);
                doorR=new Joint(parent,parts["Door_R"],Vector3.up);
            }
            front=heads.ToArray();rear=tails.ToArray();
            foreach(var lamp in front)lamp.sharedMaterial=glow;
            foreach(var lamp in rear)lamp.sharedMaterial=glow;
            lightBlock=new MaterialPropertyBlock();
            emission=glow.HasProperty(Emission)?glow.GetColor(Emission):Color.black;
            contact=parent.GetComponent<BoxCollider>();
            bike=bicycle;
            home=transform.localRotation;
            vehicle=parent;
            return true;
        }

        internal void ResetForSpawn()
        {
            if(!vehicle)return;
            lastPosition=vehicle.position;
            lastHeading=vehicle.forward;
            wheelTurns=crankTurns=steering=speed=elapsed=0f;
            doorTimeL=doorTimeR=previewRemaining=0f;
            openL=openR=false;
            transform.localRotation=home;
            SetRunningGear();
            if(!bike){doorL.Set(0);doorR.Set(0);}
            SetLights(false);
        }

        void OnDisable()=>ResetForSpawn();

        [ContextMenu("车门预览/双门开合一次")]
        public void PlayDoorPreview()
        {
            if(bike || !vehicle)return;
            SetDoors(true,true);
            previewRemaining=1.45f;
        }

        public void SetDoors(bool leftOpen,bool rightOpen)
        {
            if(bike || !vehicle)return;
            previewRemaining=0;
            openL=leftOpen;openR=rightOpen;
        }

        void AnimateDoors(float dt)
        {
            if(previewRemaining>0 && (previewRemaining-=dt)<=0)SetDoors(false,false);
            if(doorTimeL==(openL?1:0) && doorTimeR==(openR?1:0))return;
            doorTimeL=Mathf.MoveTowards(doorTimeL,openL?1:0,dt/(openL?.54f:.41f));
            doorTimeR=Mathf.MoveTowards(doorTimeR,openR?1:0,dt/(openR?.54f:.41f));
            doorL.Set(Mathf.SmoothStep(0,DoorAngle,doorTimeL));
            doorR.Set(Mathf.SmoothStep(0,-DoorAngle,doorTimeR));
        }

        void LateUpdate()
        {
            if(vehicle && Time.deltaTime>0)Advance(Time.deltaTime);
        }

        void Advance(float dt)
        {
            var heading=vehicle.forward;
            var delta=vehicle.position-lastPosition;
            delta.y=0;
            bool flying=contact && !contact.enabled;
            // A reflected car somersaults. Let its wheels coast independently of that rotation.
            if(flying)speed*=Mathf.Exp(-1.4f*dt);
            else speed=delta.magnitude/dt;
            float turns=dt*speed/(2f*Mathf.PI*radius);
            wheelTurns=Mathf.Repeat(wheelTurns+turns,1f);
            if(bike)
            {
                float yawRate=Vector3.SignedAngle(lastHeading,heading,Vector3.up)/dt;
                float target=speed<.05f?0f:Mathf.Clamp(yawRate*.19f,-23f,23f);
                steering=Mathf.Lerp(steering,target,1f-Mathf.Exp(-12f*dt));
                crankTurns=Mathf.Repeat(crankTurns+turns*(RearTeeth/FrontTeeth),1f);
            }
            else AnimateDoors(dt);
            if(bike || turns>0)SetRunningGear();
            lastHeading=heading;
            lastPosition=vehicle.position;
            elapsed+=dt;
            SetLights(flying);
        }

        void SetRunningGear()
        {
            foreach(var wheel in wheels)wheel.Set(360f*wheelTurns);
            if(!bike)return;
            transform.localRotation=Quaternion.AngleAxis(-steering*.26f,Vector3.forward)*home;
            fork.Set(steering);
            float angle=360f*crankTurns;
            crank.Set(angle);
            pedalL.Set(-angle);pedalR.Set(-angle);
            // The chain mesh runs U=0..64 around the loop. Each tooth advances one UV repeat.
            var st=chainST;
            st.z-=Mathf.Repeat(crankTurns*FrontTeeth*chainST.x,1f);
            chainBlock.SetVector(BaseMapST,st);
            if(chain)chain.SetPropertyBlock(chainBlock);
        }

        void SetLights(bool flying)
        {
            float ignition=Mathf.Exp(-elapsed*6f);
            float pulse=.5f+.5f*Mathf.Sin(elapsed*(flying?24f:8f));
            ApplyLights(front,.82f+.23f*pulse+.65f*ignition);
            ApplyLights(rear,(speed<.05f || flying?1.1f:.55f)+.26f*pulse);
        }
        void ApplyLights(MeshRenderer[] lamps,float power)
        {
            lightBlock.SetColor(Emission,emission*power);
            foreach(var lamp in lamps)if(lamp)lamp.SetPropertyBlock(lightBlock);
        }
    }
}
