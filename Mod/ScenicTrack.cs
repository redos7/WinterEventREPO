using System;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed class ScenicTrack
    {
        readonly Vector3[] points;
        readonly float[] distance;
        public float Length=>distance[points.Length];
        /// Where the sharp bend after the straight begins (the train slows from here; there was a halt at it until 2.34.42).
        public readonly float South;
        public ScenicTrack(Vector3[] knots,int south)
        {
            points=knots;distance=new float[knots.Length+1];
            for(int i=0;i<points.Length;i++)distance[i+1]=distance[i]+Vector3.Distance(points[i],points[(i+1)%points.Length]);
            South=distance[south];
        }
        public float Wrap(float s)=>Mathf.Repeat(s,Length);
        public float Ahead(float s,float target)=>Wrap(target-s);
        public float Delta(float a,float b)=>Mathf.Repeat(b-a+Length*.5f,Length)-Length*.5f;
        int Segment(float s)
        {
            int i=Array.BinarySearch(distance,s);
            return Mathf.Clamp(i<0?~i-1:i,0,points.Length-1);
        }
        Vector3 Point(int i)=>points[(i+points.Length)%points.Length];
        public Vector3 At(float s)
        {
            s=Wrap(s);int i=Segment(s);
            return Vector3.Lerp(Point(i),Point(i+1),(s-distance[i])/(distance[i+1]-distance[i]));
        }
        public Vector3 Heading(float s)=>(At(s+.55f)-At(s-.55f)).normalized;
        // Short tangent for the engine, axles and fixed fixtures beside the line.
        public Quaternion Frame(float s)
        {
            var forward=At(s-.55f)-At(s+.55f);
            forward.y=0;
            return Quaternion.LookRotation(forward,Vector3.up);
        }
        public Quaternion GradedFrame(float s)=>Quaternion.LookRotation(-Heading(s),Vector3.up);
        // Span the two axles instead of pivoting the whole coach on a short
        // tangent. Match Track::coach on the server, including its level floor.
        internal const float CoachAxle=1.52f;
        internal Pose Coach(float s,bool graded=false)
        {
            var front=At(s+CoachAxle);
            var rear=At(s-CoachAxle);
            var centre=(front+rear)*.5f;
            centre.y=At(s).y;
            var back=rear-front;
            if(!graded)back.y=0;
            return new Pose(centre,Quaternion.LookRotation(back,Vector3.up));
        }
        internal Pose Deck(float s,bool engine)=>engine?new Pose(At(s),Frame(s)):Coach(s);
        // Velocity of this point on the floor, including its turn over the last
        // physics tick. At the ends of the coach this differs from the centre.
        public Vector3 FloorVelocity(float s,float pace,Vector3 local,float hz,bool engine,Pose now)
        {
            if(pace==0)return Vector3.zero;
            var before=Deck(s-pace/hz,engine);
            return ((now.position-before.position)+(now.rotation*local-before.rotation*local))*hz;
        }
        public float Project(Vector3 position,float previous)
        {
            int index=Segment(Wrap(previous));float best=float.MaxValue,result=previous;
            for(int j=-3;j<=3;j++)
            {
                int i=(index+j+points.Length)%points.Length;
                var start=Point(i);var delta=Point(i+1)-start;
                float t=Mathf.Clamp01(Vector3.Dot(position-start,delta)/delta.sqrMagnitude);
                float square=(position-start-t*delta).sqrMagnitude;
                if(square>=best)continue;
                best=square;result=distance[i]+t*(distance[i+1]-distance[i]);
            }
            return Wrap(result);
        }
    }
}
