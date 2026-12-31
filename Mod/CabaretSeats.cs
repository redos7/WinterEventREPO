using System;
using System.Linq;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed class CabaretSeats
    {
        // One room property a seat: the hall's chairs first, then the benches and logs out of doors.
        static readonly string[] Keys=Enumerable.Range(1,120).Select(i=>"StarlightCabaret.seat."+i).ToArray();
        static int Count=VenueModel.Chairs;
        readonly VenueModel hall;
        readonly Action<Vector3,Quaternion> travel;
        int selected=-1,actor;
        Room room;
        float deadline,footOffset;
        Vector3 approach;
        Rigidbody seatedBody;
        RigidbodyConstraints addedConstraints;
        static Room Current=>CabaretNetwork.Online ? CabaretNetwork.Room : null;

        public CabaretSeats(VenueModel hall,Action<Vector3,Quaternion> travel)
        {
            this.hall=hall;
            this.travel=travel;
            Count=Mathf.Min(hall.Seats.Length,Keys.Length);
        }

        public static void Maintain(Room room,Props missing)
        {
            for(int i=0;i<Count;i++)
            {
                string key=Keys[i];
                if(!room.CustomProperties.ContainsKey(key))missing[key]=0;
                else if(room.CustomProperties[key] is int owner && owner!=0 &&
                    (!room.Players.TryGetValue(owner,out var player) || player.IsInactive))
                    Change(room,key,owner,0);
            }
        }

        /// One sits, or is about to.
        internal bool Sitting=>selected>=0;
        public bool OccupiedBy(int id)
        {
            var session=Current;
            if(session==null)return seatedBody!=null && actor==id;
            for(int i=0;i<Count;i++)if(session.CustomProperties[Keys[i]] is int owner && owner==id)return true;
            return false;
        }
        static bool Change(Room room,string key,int before,int after)=>
            room.SetCustomProperties(new Props{{key,after}},new Props{{key,before}});

        public bool Target(PlayerController pc,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            var cam=Camera.main;
            if(!cam || !Physics.Raycast(cam.ViewportPointToRay(new Vector3(.5f,.5f,0)),out var hit,2.45f,
                                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            var network=Current;int index;
            if(hall.SeatHits.TryGetValue(hit.collider,out index))
            {
                Vector3 local=pc.rb.position-hall.Root.transform.position;
                if(index<Bar.SeatsBefore&&(Mathf.Abs(local.x)>7.6f || Mathf.Abs(local.z)>7.6f) || local.y>3)return false;
            }
            else if(hall.SeatSets.TryGetValue(hit.collider,out var places))
            {
                // Of the places on a bench, the free one nearest to where one looks.
                index=-1;float best=float.MaxValue;
                foreach(int place in places)
                {
                    float d=(hall.Seats[place].position-hit.point).sqrMagnitude+(network?.CustomProperties[Keys[place]] is int taken && taken!=0?100:0);
                    if(d<best){best=d;index=place;}
                }
                if(index<0)return false;
            }
            else return false;
            bool outdoors=!hall.HallChair(index);
            // Out of doors one sits on the Event Server of 2.16 and later only (it keeps the places).
            if(outdoors&&!NativeCabaretClient.Implements("outdoor_seats"))return false;
            // The third chairs (2.30) only where the world has them (VenueModel.ShowThirdChairs hides them elsewhere).
            if(index>=VenueModel.Chairs&&!outdoors&&NativeCabaretClient.Active&&!NativeCabaretClient.Implements("third_chairs"))return false;string thing=outdoors&&hall.SeatKinds.TryGetValue(index,out var kind)&&kind=="LogSeat"?L.T("бревно"):outdoors?Bar.Seat(hall.SeatKinds.TryGetValue(index,out var bar)?bar:"")??L.T("скамейку"):L.T("скамейку");if(index>=Bar.SeatsBefore&&NativeCabaretClient.Active&&!Bar.Supported)return false;
            // The logs round the courtyard's fire (2.34.46) likewise.
            if(outdoors&&NativeCabaretClient.Active&&hall.CourtSeat(index)&&!NativeCabaretClient.Implements("court_logs"))return false;
            object owner=network?.CustomProperties[Keys[index]];
            if(network!=null && !(owner is int)){hint=L.T("Минутку…");return true;}
            if(owner is int held && held!=0){hint=L.T("Занято");return true;}
            hint=outdoors?key+L.T("   Сесть на ")+thing:key+L.T("   Сесть в кресло ")+(hall.ThirdChairNumber.TryGetValue(index,out int number)?number:index+1);
            if(!pressed)return true;
            int mine=network==null?1:CabaretNetwork.Actor;
            if(network!=null && !Change(network,Keys[index],0,mine))return true;
            selected=index;room=network;actor=mine;deadline=Time.unscaledTime+4f;
            if(room==null)Sit(pc);
            return true;
        }

        void Sit(PlayerController pc)
        {
            var chair=hall.Seats[selected];
            if(NativeCabaretClient.Active){seatedBody=pc.rb;var facingNative=Quaternion.LookRotation(-chair.forward,Vector3.up);if(CameraAim.Instance)CameraAim.Instance.SetPlayerAim(facingNative,true);return;}
            approach=pc.rb.position;
            footOffset=pc.col && pc.col.enabled ? Mathf.Clamp(approach.y-pc.col.bounds.min.y,0,1.25f) : .05f;
            var facing=Quaternion.LookRotation(-chair.forward,Vector3.up);
            // Leave a little space behind the player's collider for the upholstered back.
            var position=chair.position-chair.forward*.11f+Vector3.up*(.51f+footOffset);
            travel(position,facing);
            if(CameraAim.Instance)CameraAim.Instance.SetPlayerAim(facing,true);
            seatedBody=pc.rb;
            var lockAxes=RigidbodyConstraints.FreezePositionX|RigidbodyConstraints.FreezePositionZ;
            addedConstraints=lockAxes & ~seatedBody.constraints;
            seatedBody.constraints|=lockAxes;
            Hold(pc);
        }

        static void Hold(PlayerController pc)
        {
            pc.MoveMult(0,.15f);
            pc.CrouchOverride(.15f);
        }

        public bool Tick(PlayerController pc,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            if(selected<0)return false;
            if(room!=Current){Release();return false;}
            var chair=hall.Seats[selected];
            int owner=room==null?actor:room.CustomProperties[Keys[selected]] as int? ?? 0;
            if(!seatedBody)
            {
                hint=L.T("Садимся…");
                if(Vector3.Distance(pc.rb.position,chair.position+Vector3.up*.5f)>2.8f ||
                   (owner!=0 && owner!=actor) || pressed || Time.unscaledTime>=deadline)Release();
                else if(owner==actor)Sit(pc);
                return true;
            }
            if(pc.rb!=seatedBody || owner!=actor || Vector3.Distance(pc.rb.position,chair.position)>2.2f)
            {
                Release();return false;
            }
            hint=key+L.T("   Встать");
            if(pressed || SemiFunc.InputDown(InputKey.Jump) || SemiFunc.InputDown(InputKey.Tumble))
            {
                if(TryStand(pc,chair))return true;
                hint=L.T("Проход занят   •   ")+key+L.T(" — попробовать ещё раз");
            }
            Hold(pc);return true;
        }

        bool TryStand(PlayerController pc,Transform chair)
        {
            if(NativeCabaretClient.Active){Change(room,Keys[selected],actor,0);return true;}
            Vector3 floor=approach;floor.y=chair.position.y;
            if(!ClearFloor(floor,pc))
            {
                bool found=false;
                // Try both sides and the aisle behind the chair when another guest has moved in.
                for(int ring=0;ring<3 && !found;ring++)
                    for(int step=0;step<12 && !found;step++)
                    {
                        var offset=Quaternion.Euler(0,step*30,0)*chair.forward*(.9f+.4f*ring);
                        floor=chair.position+offset;found=ClearFloor(floor,pc);
                    }
                if(!found)return false;
            }
            var dest=floor+Vector3.up*(footOffset+.025f);
            var facing=Quaternion.Euler(0,pc.transform.eulerAngles.y,0);
            Release();travel(dest,facing);return true;
        }

        bool ClearFloor(Vector3 floor,PlayerController pc)
        {
            Vector3 local=floor-hall.Root.transform.position;
            if(hall.HallChair(selected) && (Mathf.Abs(local.x)>7.12f || Mathf.Abs(local.z)>7.12f))return false;
            var avatar=PlayerAvatar.instance.transform;
            foreach(var c in Physics.OverlapCapsule(floor+Vector3.up*.34f,floor+Vector3.up*1.48f,
                                                    .30f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(!c.transform.IsChildOf(pc.transform) && !c.transform.IsChildOf(avatar))return false;
            return true;
        }

        public void Release()
        {
            if(selected<0)return;
            if(seatedBody)seatedBody.constraints &= ~addedConstraints;
            // Send even for pending requests. The ordered release follows the claim,
            // and its owner check leaves the winner of a competing claim alone.
            if(room!=null && room==Current)Change(room,Keys[selected],actor,0);
            selected=-1;seatedBody=null;room=null;addedConstraints=0;
        }
    }
}
