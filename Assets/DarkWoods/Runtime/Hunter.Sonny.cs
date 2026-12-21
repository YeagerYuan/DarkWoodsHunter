using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        // The player remains StoryLocked. Only Look reaches the camera while waiting.
        readonly List<Renderer> hiddenForReply = new();
        bool waitingForReply;
        float savedReplyFov;

        internal void BeginSonnyReply()
        {
            if(waitingForReply)return;
            waitingForReply=true;
            savedReplyFov=eye.fieldOfView;
            eye.fieldOfView=BaseFov;
            // Includes the first-person rig, outgoing weapon, dressing and preview body.
            foreach(var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if(renderer.forceRenderingOff)continue;
                renderer.forceRenderingOff=true;
                hiddenForReply.Add(renderer);
            }
            Lock(true);
            ReplyView(Vector2.zero);
        }

        internal void TurnForReply()
        {
            if(waitingForReply)ReplyView(Look()*(.09f*sensitivity));
        }

        void ReplyView(Vector2 delta)
        {
            transform.Rotate(0,delta.x,0);
            pitch=Mathf.Clamp(pitch-delta.y,-85f,85f);
            eye.transform.localPosition=Vector3.up*(motor.height-.14f);
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
        }

        internal void EndSonnyReply()
        {
            if(!waitingForReply)return;
            waitingForReply=false;
            foreach(var renderer in hiddenForReply)
                if(renderer)renderer.forceRenderingOff=false;
            hiddenForReply.Clear();
            if(!eye)return;
            eye.fieldOfView=savedReplyFov;
            if(motor)UpdateCameraTransform();
        }
    }
}
