using System;

namespace PriestCatEars
{
    public sealed class EarPlacement
    {
        public float X, Y, Width, Height, Angle;
        public bool Rear, Right;
        public bool Individual;
        public bool BehindHat;
        public double RootX=.5, RootY=.85;
        public double RootFadeEnd=.90,RootFadeSpan=.14;
        public EarPlacement(float x,float y,float w,float h,float angle,bool rear,bool right)
        {X=x;Y=y;Width=w;Height=h;Angle=angle;Rear=rear;Right=right;}
    }

    public static class EarLayout
    {
        public static int TopPadding(string name,int width,int height)
        {return height==1024 && (width==700 || name=="kangae") ? 64 : 0;}
        private static EarPlacement[] Pair(bool rear,float lx,float ly,float lw,float lh,float la,float rx,float ry,float rw,float rh,float ra)
        {return new[]{new EarPlacement(lx,ly,lw,lh,la,rear,false),new EarPlacement(rx,ry,rw,rh,ra,rear,true)};}
        private static EarPlacement[] MountedFront(float offsetX,float offsetY)
        {
            // Mount on the crown, with a smaller far ear and a larger near ear.
            // The 64px transparent margin lets the ears extend above the original texture.
            var left=new EarPlacement(309+offsetX,95+offsetY,58,37,0,false,false)
                {Individual=true,RootX=.42,RootY=.86};
            // This compact cloth ear includes its curved mounting seam in the artwork.
            // Seat that seam over the crown and soften only the final edge into the hat.
            var right=new EarPlacement(424+offsetX,105.4f+offsetY,58,48,0,false,true)
                {Individual=true,RootX=.62,RootY=.82,RootFadeEnd=1.0,RootFadeSpan=.08};
            return new[]{left,right};
        }
        public static EarPlacement[] For(string name,int width,int height)
        {
            EarPlacement[] result;
            switch(name)
            {
                case "priest_attack_wait1": result=Pair(true,326,53,55,49,-6,429,50,54,48,-6);break;
                case "priest_attack_magicCharge1":
                case "priest_attack_magicUse1": result=Pair(true,330,50,58,50,0,450,48,56,50,0);break;
                case "priest_attack_throw1": result=Pair(true,291,102,60,52,-28,392,55,56,50,-28);break;
                case "priest_attack_heal1": result=Pair(true,378,62,56,48,30,471,100,56,48,30);break;
                case "priest_attack_prepare2": result=Pair(true,372,156,56,48,30,465,194,56,48,30);break;
                case "priest_attack_prepare1": result=Pair(false,460,164,60,54,15,590,195,57,52,20);break;
                case "priest_attack_attack1": result=Pair(true,297,179,62,54,-30,376,127,58,52,-30);break;
                case "priest_attack_attack2": result=Pair(true,306,175,58,52,-22,426,179,56,50,-12);break;
                case "priest_attack_skillA1_x2": result=Pair(true,356,52,55,50,-7,467,49,55,50,-7);break;
                case "priest_attack_skillD1_x2": result=Pair(true,952,617,55,50,-4,1065,614,54,50,-4);break;
                case "back": result=Pair(true,166,56,65,56,-15,295,57,60,52,-12);break;
                case "kangae": result=MountedFront(-82,8);break;
                default:
                    if(name.StartsWith("priest_attack_",StringComparison.Ordinal)) throw new InvalidOperationException("Unmapped battle pose "+name);
                    if(width==700 && height==1024) result=MountedFront(0,0);
                    else if(width==530 && height==1024) result=Pair(false,195,110,62,56,-12,326,106,60,54,10);
                    else if(width==2048 && height==1421) result=Pair(false,850,68,68,55,-5,986,67,63,52,-10);
                    else throw new InvalidOperationException("Unmapped portrait "+name);
                    break;
            }
            if(name.EndsWith("_x2",StringComparison.Ordinal))
            {
                // The original head pixels match across both frames; retain each frame's own canvas origin.
                var expanded=new EarPlacement[4];
                for(int i=0;i<2;i++)
                {
                    var p=result[i];expanded[i]=p;
                    expanded[i+2]=new EarPlacement(p.X+width/2,p.Y,p.Width,p.Height,p.Angle,p.Rear,p.Right)
                        {Individual=p.Individual,RootX=p.RootX,RootY=p.RootY,BehindHat=p.BehindHat,RootFadeEnd=p.RootFadeEnd,RootFadeSpan=p.RootFadeSpan};
                }
                result=expanded;
            }
            return result;
        }
    }

    // Packed ARGB pixels, top-left origin. Shared by native rendering and the offline visual review.
    public sealed class EarRaster
    {
        private readonly int[] pixels;
        private readonly int width,x0,y0,spanX,spanY;
        public EarRaster(int[] pixels,int width,int height,bool? right)
        {
            this.pixels=pixels;this.width=width;
            int from=right==true?width/2:0,to=right==false?width/2:width;
            int left=to,top=height,lastX=-1,lastY=-1;
            for(int y=0;y<height;y++) for(int x=from;x<to;x++)
                if((uint)pixels[y*width+x]>>24>3)
                {left=Math.Min(left,x);top=Math.Min(top,y);lastX=Math.Max(lastX,x);lastY=Math.Max(lastY,y);}
            if(lastX<left) throw new InvalidOperationException("Empty ear half");
            x0=left;y0=top;spanX=lastX-left+1;spanY=lastY-top+1;
        }
        public void DrawAttached(int[] target,int tw,int th,EarPlacement p,float shade)
        {
            double angle=p.Angle*Math.PI/180,co=Math.Cos(angle),si=Math.Sin(angle);
            double ax=p.Width*p.RootX,ay=p.Height*p.RootY;
            int radius=(int)Math.Ceiling(p.Width+p.Height);
            int minX=Math.Max(0,(int)p.X-radius),maxX=Math.Min(tw,(int)p.X+radius);
            int minY=Math.Max(0,(int)p.Y-radius),maxY=Math.Min(th,(int)p.Y+radius);
            for(int y=minY;y<maxY;y++) for(int x=minX;x<maxX;x++)
            {
                uint original=(uint)target[y*tw+x];
                double oa=(original>>24)/255.0;
                double r=0,g=0,b=0,a=0,fr=0,fg=0,fb=0,fa=0;
                for(int sy=0;sy<2;sy++) for(int sx=0;sx<2;sx++)
                {
                    double dx=x+(sx+.5)/2-p.X,dy=y+(sy+.5)/2-p.Y;
                    double u=(co*dx+si*dy+ax)/p.Width,v=(-si*dx+co*dy+ay)/p.Height;
                    if(u<0||v<0||u>=1||v>=1) continue;
                    uint sample=(uint)pixels[(y0+(int)(v*spanY))*width+x0+(int)(u*spanX)];
                    double sa=(sample>>24)/1020.0;
                    // Only the root tucks behind the hat; hiding the whole ear makes tilted poses disappear.
                    double front=p.BehindHat ? 0 : Math.Max(0,Math.Min(1,(p.RootFadeEnd-v)/p.RootFadeSpan));
                    a+=sa;r+=((sample>>16)&255)*sa*shade;g+=((sample>>8)&255)*sa*shade;b+=(sample&255)*sa*shade;
                    fa+=sa*front;fr+=((sample>>16)&255)*sa*shade*front;fg+=((sample>>8)&255)*sa*shade*front;fb+=(sample&255)*sa*shade*front;
                }
                if(a<=0) continue;
                double alpha=oa+a*(1-oa);
                int rr=(int)Math.Round((((original>>16)&255)*oa*(1-fa)+r*(1-oa)+fr*oa)/alpha);
                int gg=(int)Math.Round((((original>>8)&255)*oa*(1-fa)+g*(1-oa)+fg*oa)/alpha);
                int bb=(int)Math.Round(((original&255)*oa*(1-fa)+b*(1-oa)+fb*oa)/alpha);
                int aa=(int)Math.Round(alpha*255);
                target[y*tw+x]=(aa<<24)|(rr<<16)|(gg<<8)|bb;
            }
        }
    }
}
