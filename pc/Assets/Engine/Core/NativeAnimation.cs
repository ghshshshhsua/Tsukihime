using System;
namespace Moonlit.Core
{
    // Original table conventions and sampling rules: original NSO 0x97710 / 0x961b0.
    public static class NativeAnimation
    {
        static int V(NativeAnimationData animation,int row,int property)=>animation.keys[row].values[property];
        static bool Missing(int value,int hold,int none)=>value==hold||value==none;
        public static float Ease(float time,float basis,float delta,float duration,int curve)
        {
            if(duration<=0)return basis+delta;
            float x=time/duration,y=x-1;
            switch(curve)
            {
                case 2:return basis+x*x*delta;
                case 3:return basis-x*delta*(x-2);
                case 4:float t=time/(duration*.5f);return (float)(basis+(t<1?(double)delta*.5*(double)t*t:(double)delta*-.5*((t-1)*(t-3)-1)));
                case 6:return (float)(basis+(double)x*x*(x*delta));
                case 7:return (float)(basis+((double)y*y*y+1)*delta);
                case 34:return basis+x*x*delta*(x*2.70158f-1.70158f);
                case 35:return basis+(y*y*(y*2.70158f+1.70158f)+1)*delta;
                default:return NativeExtendedEasing.Ease(time,basis,delta,duration,curve);
            }
        }
        public static float Sample(NativeAnimationData animation,float time,float current,int property)
        {
            if(animation==null||animation.keys==null||animation.keys.Length==0)return current;
            int first=0,last=animation.keys.Length-1,row=0;
            if(time<V(animation,first,0))return current;
            while(row<=last&&time>V(animation,row,0))row++;
            if(row>last)return current;
            int hold=property==0||property==8?-100001:-32767,none=property==0||property==8?-100000:-32766;
            int next=row;
            while(next<last&&V(animation,next,property)==none)next++;
            float valueNext=V(animation,next,property),timeNext=V(animation,next,0),valuePrevious=current,timePrevious=0;
            if(row==first||timeNext<=time)
            {
                int previous=next;
                while(previous>first&&Missing(V(animation,previous,property),hold,none))previous--;
                valuePrevious=V(animation,previous,property);
            }
            else
            {
                int previous=row-1;
                while(previous>first&&V(animation,previous,property)==none)previous--;
                valuePrevious=V(animation,previous,property);timePrevious=V(animation,previous,0);
                if(valueNext!=hold&&valuePrevious==hold&&previous>first)
                {
                    previous--;
                    while(previous>first&&Missing(V(animation,previous,property),hold,none))previous--;
                    valuePrevious=V(animation,previous,property);
                }
            }
            if(valueNext==hold)
            {
                int previous=row;
                while(previous>first&&Missing(V(animation,previous,property),hold,none))previous--;
                int value=V(animation,previous,property);return Missing(value,hold,none)?current:value;
            }
            if(valuePrevious==hold)return current;
            if(valueNext==none)
            {
                int previous=last;
                while(previous>first&&V(animation,previous,property)==none)previous--;
                return V(animation,previous,property)==none?current:V(animation,previous,property);
            }
            if(valuePrevious==none)return current;
            float ratio=1;
            if(timeNext>timePrevious)
            {
                int curve=0;
                if(animation.id!=9999)
                {
                    int control=row==first?row:row-1;
                    while(control>first&&(V(animation,control,property)==none||Missing(V(animation,control,1),-32767,-32766)))control--;
                    int candidate=V(animation,control,1);if(!Missing(candidate,-32767,-32766))curve=candidate;
                }
                ratio=Ease(time-timePrevious,0,1,timeNext-timePrevious,curve);
            }
            if(property>=17||property==15)return valuePrevious;
            int modeControl=row==first?row:row-1;
            while(modeControl>first&&Missing(V(animation,modeControl,2),-32767,-32766))modeControl--;
            int mode=V(animation,modeControl,2);
            if(mode==2)return valuePrevious;
            if(mode==1&&Spline(animation,current,property,row,out var before,out var after))
                return valuePrevious+ratio*(((valueNext-valuePrevious)-(after+before+before))+ratio*(before*3f+ratio*(after-before)));
            return valuePrevious+(valueNext-valuePrevious)*ratio;
        }
        // Original972c0 reduces absent/repeated knots before calculating the
        // two cubic coefficients. Reproduce its float operation order, including
        // the native forward-elimination term; do not replace it with a library
        // spline, whose output differs from the shipped game.
        static bool Spline(NativeAnimationData a,float current,int property,int row,out float before,out float after)
        {
            before=after=0;int last=a.keys.Length-1;if(row==0||last<2)return false;
            int hold=property==0||property==8?-100001:-32767,none=property==0||property==8?-100000:-32766;
            var points=new float[a.keys.Length];var map=new int[a.keys.Length];int count=1;
            float Resolved(int i){while(i>0&&Missing(V(a,i,property),hold,none))i--;int value=V(a,i,property);return Missing(value,hold,none)?current:value;}
            points[0]=Resolved(0);
            for(int i=1;i<last;i++)
            {
                int value=V(a,i,property);
                if(value==none||(V(a,i-1,property)==value&&value==V(a,i+1,property)))map[i]=count-1;
                else{points[count]=Resolved(i);map[i]=count++;}
            }
            if(V(a,last-1,property)!=V(a,last,property)&&V(a,last,property)!=hold){points[count]=Resolved(last);map[last]=count++;}
            if(count<3)return false;
            var coefficients=new float[count];var diagonal=new float[count];
            for(int i=0;i<count-1;i++)diagonal[i+1]=points[i+1]-points[i];
            float priorDelta=diagonal[2],priorDiagonal=4f;
            coefficients[1]=priorDelta-diagonal[1];diagonal[1]=4f;
            for(int i=2;i<=count-2;i++)
            {
                float inverse=1f/priorDiagonal,delta=diagonal[i+1];
                coefficients[i]=(delta-priorDelta)-priorDiagonal*inverse;
                priorDiagonal=4f-inverse;diagonal[i]=priorDiagonal;priorDelta=delta;
            }
            int end=count-2;coefficients[end]-=coefficients[end+1];
            for(int i=end;i>0;i--)coefficients[i]=(coefficients[i]-coefficients[i+1])/diagonal[i];
            before=coefficients[map[row-1]];after=coefficients[map[row-1]+1];return true;
        }
        public static float Time(NativeAnimationData animation,int frame)
        {
            float time=frame*50f/3f;
            if(time<=animation.duration)return time;
            if(animation.loopStart==0)return animation.duration;
            int start=animation.loopStart>=animation.duration?1:animation.loopStart,duration=Math.Max(2,animation.duration),whole=(int)time;
            int wrapped=start==1?whole%duration:(whole-start)%(duration-start)+start;
            return time-whole+wrapped;
        }
    }
}
