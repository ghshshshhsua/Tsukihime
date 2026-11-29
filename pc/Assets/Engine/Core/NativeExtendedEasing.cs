using System;
namespace Moonlit.Core
{
    // Original961b0. Keep single-precision intermediates where the native
    // dispatcher uses S registers, including its mixed float/double families.
    public static class NativeExtendedEasing
    {
        static double Pow2(float value)=>Math.Pow(2,(double)value);
        static float Bounce(float x)
        {
            if(x<.36363637f)return x*x*7.5625f;
            float y,offset;
            if(x<.72727275f){y=x-.54545456f;offset=.75f;}
            else if(x<.90909094f){y=x-.8181818f;offset=.9375f;}
            else{y=x-.95454544f;offset=.984375f;}
            return y*7.5625f*y+offset;
        }
        static double ElasticSine(float t,float duration,float period)=>Math.Sin((double)(t*duration+period*-.25f)*6.283185307179586/(double)period);
        public static float Ease(float time,float basis,float delta,float duration,int curve)
        {
            if(duration<=0)return basis+delta;
            float x=time/duration,y=x-1,t=time/(duration*.5f),u=t-2,h=delta*.5f;
            switch(curve)
            {
                case 2:return x*x*delta+basis;
                case 3:return basis-x*delta*(x-2);
                case 4:return (float)((t<1?(double)delta*.5*(double)t*t:(double)delta*-.5*((t-1)*(t-3)-1))+basis);
                case 5:
                    if(time<duration*.5f){float z=(time+time)/duration;return basis+delta*-.5f*z*(z-2);}
                    else{float z=((time+time)-duration)/duration;return z*z*delta*.5f+delta*.5f+basis;}
                case 6:return (float)((double)x*x*(x*delta)+basis);
                case 7:return (float)(((double)y*y*y+1)*delta+basis);
                case 8:return (float)((t<1?(double)delta*.5*Math.Pow(t,3):(double)delta*.5*((double)u*u*u+2))+basis);
                case 9:
                    if(time<duration*.5f){float z=(time+time)/duration-1;return (float)(((double)z*z*z+1)*h+basis);}
                    else{float z=((time+time)-duration)/duration;return (float)((double)z*z*(z*delta*.5f)+(h+basis));}
                case 10:return (float)(Math.Pow(x,3)*(x*delta)+basis);
                case 11:return (float)(basis-(Math.Pow(y,3)*y-1)*delta);
                case 12:return (float)((t<1?(double)delta*.5*Math.Pow(t,4):(double)delta*-.5*(Math.Pow(u,3)*u-2))+basis);
                case 13:
                    if(time<duration*.5f){float z=(time+time)/duration-1;return (float)((Math.Pow(z,3)*z-1)*(delta*-.5f)+basis);}
                    else{float z=((time+time)-duration)/duration;return (float)(Math.Pow(z,3)*(z*delta*.5f)+(h+basis));}
                case 14:return (float)(Math.Pow(x,4)*(x*delta)+basis);
                case 15:return (float)((Math.Pow(y,4)*y+1)*delta+basis);
                case 16:return (float)((t<1?(double)delta*.5*Math.Pow(t,5):(double)delta*.5*(Math.Pow(u,4)*u+2))+basis);
                case 17:
                    if(time<duration*.5f){float z=(time+time)/duration-1;return (float)((Math.Pow(z,4)*z+1)*h+basis);}
                    else{float z=((time+time)-duration)/duration;return (float)(Math.Pow(z,4)*(z*delta*.5f)+(h+basis));}
                case 18:return (float)((double)delta-Math.Cos((double)x*1.5707963267948966)*delta+basis);
                case 19:return (float)(Math.Sin((double)x*1.5707963267948966)*delta+basis);
                case 20:return (float)(basis+(double)delta*-.5*(Math.Cos((double)time*3.141592653589793/duration)-1));
                case 21:
                    if(time<duration*.5f)return (float)(Math.Sin((double)((time+time)/duration)*1.5707963267948966)*h+basis);
                    else return (float)((double)h-Math.Cos((double)(((time+time)-duration)/duration)*1.5707963267948966)*h+(h+basis));
                case 22:return basis-((float)Math.Sqrt(1-x*x)-1)*delta;
                case 23:return (float)Math.Sqrt(1-y*y)*delta+basis;
                case 24:return (float)((t<1?(double)delta*-.5*(Math.Sqrt(1-(double)t*t)-1):(double)delta*.5*((float)Math.Sqrt(1-u*u)+1))+basis);
                case 25:
                    if(time<duration*.5f){float z=(time+time)/duration-1;return delta*.5f*(float)Math.Sqrt(1-z*z)+basis;}
                    else{float z=((time+time)-duration)/duration;return (h+basis)-((float)Math.Sqrt(1-z*z)-1)*h;}
                case 26:if(time==0)return basis;return (float)(Pow2((x-1)*10)*delta+basis+(double)delta*-.001);
                case 27:if(time==duration)return delta+basis;return (float)((double)delta*1.001*(1-Pow2(time*-10/duration))+basis);
                case 28:
                    if(time==0)return basis;if(time==duration)return basis+delta;
                    return t<1?(float)((double)delta*.5*Pow2((t-1)*10)+basis+(double)delta*-.0005):(float)((double)delta*.5*1.0005*(2-Pow2((t-1)*-10))+basis);
                case 29:
                    if(time<duration*.5f){float z=time+time;if(z==duration)return h+basis;return (float)((double)h*1.001*(1-Pow2(z*-10/duration))+basis);}
                    else{float z=(time+time)-duration,b=h+basis;if(z==0)return b;return (float)(Pow2((z/duration-1)*10)*h+b+(double)h*-.001);}
                case 30:if(time==0)return basis;if(x==1)return basis+delta;return (float)(basis-Pow2(y*10)*delta*ElasticSine(y,duration,duration*.3f));
                case 31:if(time==0)return basis;if(x==1)return basis+delta;return (float)(Pow2(x*-10)*delta*ElasticSine(x,duration,duration*.3f)+delta+basis);
                case 32:
                    if(time==0)return basis;if(t==2)return basis+delta;
                    float z32=t-1,period=duration*.45f;double wave=Math.Sin((double)(z32*duration-period*.25f)*6.283185307179586/period);
                    return t<1?(float)(basis+Pow2(z32*10)*delta*wave*-.5):(float)(Pow2(z32*-10)*delta*wave*.5+delta+basis);
                case 33:
                    float doubled=time+time;
                    if(time>=duration*.5f){float b=h+basis,z=doubled-duration;if(z==0)return b;z/=duration;if(z==1)return h+b;z-=1;return (float)(b-Pow2(z*10)*h*ElasticSine(z,duration,duration*.3f));}
                    else{if(doubled==0)return basis;float z=doubled/duration;if(z==1)return h+basis;return (float)(Pow2(z*-10)*h*ElasticSine(z,duration,duration*.3f)+h+basis);}
                case 34:return x*x*delta*(x*2.70158f-1.70158f)+basis;
                case 35:return (y*y*(y*2.70158f+1.70158f)+1)*delta+basis;
                case 36:return (float)((t<1?(double)delta*.5*(double)t*t*(t*3.5949097f-2.5949097f):(double)delta*.5*(u*u*(u*3.5949097f+2.5949097f)+2))+basis);
                case 37:
                    if(time<duration*.5f){float z=(time+time)/duration-1;return delta*.5f*(z*z*(z*2.70158f+1.70158f)+1)+basis;}
                    else{float z=((time+time)-duration)/duration;return z*z*delta*.5f*(z*2.70158f-1.70158f)+h+basis;}
                case 38:return delta-(Bounce((duration-time)/duration)*delta+0f)+basis;
                case 39:
                    double b39=x,v;
                    if(b39<.36363636363636365)v=b39*b39*7.5625;
                    else{double offset;if(b39<.7272727272727273){b39=(float)(b39-.5454545454545454);offset=.75;}else if(b39<.9090909090909091){b39=(float)(b39-.8181818181818182);offset=.9375;}else{b39=(float)(b39-.9545454545454546);offset=.984375;}v=b39*7.5625*b39+offset;}
                    return (float)(v*delta+basis);
                case 40:
                    if(time>=duration*.5f)return h+(Bounce(((time+time)-duration)/duration)*delta+0f)*.5f+basis;
                    return ((delta-(Bounce((duration-(time+time))/duration)*delta+0f))+0f)*.5f+basis;
                case 41:
                    if(time>=duration*.5f)return (h-(Bounce((duration-((time+time)-duration))/duration)*h+0f))+h+basis;
                    return Bounce((time+time)/duration)*delta*.5f+basis;
                default:return time*delta/duration+basis;
            }
        }
    }
}
