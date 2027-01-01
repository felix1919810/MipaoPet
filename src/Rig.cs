using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mipao {
// All joint positions below are in local coordinates of a 512 x 512 atlas cell.
// Evaluate the inverse deformation at cage nodes; interpolate texture coordinates
// between adjacent nodes. A common warp keeps the outline continuous at joints.
internal sealed class Rig {
    internal double TouchAt=-10,ExpressionAt;
    internal bool Still;
    internal const double CheerPeriod=1.36;
    internal double Pull,LandAt=-10;
    internal int TouchZone=-1;
    internal static double Impulse(double elapsed){
        if(elapsed<=0||elapsed>=1.2)return 0;
        double u=Math.Min(1,elapsed/.60);
        return 4.2*u*(1-u)*(1-u)*(1-u);
    }
    const int Size=512, Cell=8, Nodes=Size/Cell+1;
    const int Fixed=256;
    readonly int[] mapX=new int[Nodes*Nodes],mapY=new int[Nodes*Nodes];
    readonly uint[] surface=new uint[Size*Size],face=new uint[Size*Size];
    readonly WriteableBitmap image=new WriteableBitmap(Size,Size,96,96,PixelFormats.Pbgra32,null);
    static readonly uint[][] atlas=new uint[13][];
    static uint[] Original(Pose p){
        int index=p==Pose.Lift?0:p==Pose.Cheer?(int)Pose.Hug:(int)p;
        if(atlas[index]==null){
            var source=new FormatConvertedBitmap(Whale.Frame(p),PixelFormats.Pbgra32,null,0);
            if(source.PixelWidth!=Size||source.PixelHeight!=Size)throw new InvalidOperationException("Rig atlas size");
            var pixels=new uint[Size*Size];
            source.CopyPixels(pixels,Size*4,0);
            if(index>=7)for(int j=0;j<pixels.Length;j++)if((pixels[j]>>24)<130)pixels[j]=0;
            atlas[index]=pixels;
        }
        return atlas[index];
    }
    static double Ramp(double a,double b,double v){
        double f=(v-a)/(b-a);
        return f<0?0:f>1?1:f*f*(3-2*f);
    }
    static double Patch(double x,double y,double cx,double cy,double rx,double ry){
        double u=(x-cx)/rx,v=(y-cy)/ry;
        return 1-Ramp(.07,1,u*u+v*v);
    }
    // Single asymmetric blinks separated by several seconds.
    internal static double Blink(double t){
        double p=t%14.6;
        double start=p>=10.5?10.5:p>=5.6?5.6:1.25;
        double u=p-start;
        return Ramp(0,.105,u)*(1-Ramp(.16,.32,u));
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static uint Mix(uint a,uint b,int weight){
        const uint lanes=0x00ff00ff;
        uint f=(uint)weight,g=256-f;
        uint rb=(((a&lanes)*g+(b&lanes)*f)>>8)&lanes;
        uint ag=(((a>>8)&lanes)*g+((b>>8)&lanes)*f)&0xff00ff00;
        return rb|ag;
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static uint Sample(uint[] p,int x,int y){
        int sx=x>>8,sy=y>>8;
        if((uint)sx>=511||(uint)sy>=511)return 0;
        int k=sy*Size+sx;
        return Mix(Mix(p[k],p[k+1],x&255),Mix(p[k+Size],p[k+Size+1],x&255),y&255);
    }
    // Local eye space follows the tilt of the face. Keep the outer corners in
    // place while shifting the iris. Draw a curved, tapered lash as the lid closes.
    void Eye(uint[] raw,int cx,int cy,double angle,double lx,double ly,double close,bool right){
        double co=Math.Cos(angle),si=Math.Sin(angle);
        for(int y=cy-32;y<=cy+32;y++)for(int x=cx-34;x<=cx+34;x++){
            double u=(x-cx)*co+(y-cy)*si,v=(y-cy)*co-(x-cx)*si;
            double r=u*u/(26*26)+v*v/(22*22);
            if(r>1.48)continue;
            double follow=1-Ramp(.14,.96,r);
            int k=y*Size+x;
            uint original=Sample(raw,(int)((x-4.4*lx*follow)*Fixed),(int)((y-3.1*ly*follow)*Fixed));
            if(close<=0){face[k]=original;continue;}
            double edge=1-Ramp(.89,1.43,r);
            double a=u/24.0,au=Math.Abs(a);
            double lash=4-7*a*a;
            double height=lash-(1-close)*(24-9*a*a);
            double fill=Ramp(0,.5,close)*(1-Ramp(height-1,height+1,v));
            fill=Math.Max(fill,Ramp(.55,.96,close));
            uint skin=Mix(0xffffede4,0xffffd9d2,(int)(256*Ramp(-12,23,v)));
            uint col=Mix(original,skin,(int)(256*fill*edge));
            double taper=1-Ramp(.68,1.08,au);
            double pen=1-Ramp(1.6*taper,1.2+2.4*taper,Math.Abs(v-height));
            if(au>1.08)pen=0;
            double outer=right?u:-u;
            if(outer>14&&outer<25){
                double tip=1-Ramp(.4,1.7,Math.Abs(v-height+(outer-14)*.55));
                pen=Math.Max(pen,tip*(1-Ramp(21,25,outer)));
            }
            face[k]=Mix(col,0xff24182b,(int)(256*pen*Ramp(.05,.46,close)));
        }
    }
    uint[] AnimateEyes(Pose p,double t,double lx,double ly,string expression){
        uint[] raw=Original(p);
        if((int)p>=7||p==Pose.Love||p==Pose.Sleep||p==Pose.Lunch)return raw;
        Array.Copy(raw,face,raw.Length);
        double blink=Blink(t);
        if(p==Pose.Hide){
            Eye(raw,253,220,-.52,lx,ly,blink,false);Eye(raw,319,180,-.52,lx,ly,blink,true);
        }else if(p==Pose.Think){
            Eye(raw,207,181,-.33,lx,ly,blink,false);Eye(raw,279,157,-.33,lx,ly,blink,true);
        }else{
            Eye(raw,219,206,-.27,lx,ly,blink,false);
            // A wink starts on the cue, not at a multiple of global uptime.
            double elapsed=t-ExpressionAt;
            double wink=expression=="wink"?Math.Max(blink,Ramp(.02,.12,elapsed)*(1-Ramp(.50,.68,elapsed))):blink;
            Eye(raw,289,186,-.27,lx,ly,wink,true);
            if(expression=="blush"){
                Flush(214,231);Flush(300,207);
            }
        }
        return face;
    }

    void Flush(int cx,int cy){
        for(int y=cy-9;y<=cy+9;y++)for(int x=cx-18;x<=cx+18;x++){
            double a=(x-cx)/18.0,b=(y-cy)/9.0;
            double gain=Math.Max(0,1-a*a-b*b);
            if(gain<=0)continue;
            int i=y*Size+x;
            if((face[i]>>24)>246&&((face[i]>>16)&255)>158)
                face[i]=Mix(face[i],0xffff617b,(int)(gain*155));
        }
    }
    void Cage(Pose p,double t,double lookX,double lookY,double tailSpeed,double mouth,string expression){
        bool snooze=p==Pose.Sleep,love=p==Pose.Love,peek=p==Pose.Hide,meal=p==Pose.Lunch,think=p==Pose.Think,lift=p==Pose.Lift;
        double air=Math.Sin((snooze?1.68:2.48)*t);
        double slow=Math.Sin(1.45*t+.3),attention=Math.Sin(2.2*t-.35);
        double fluff=3*Math.Sin(1.85*t);
        double curlsL=.52*Math.Sin(1.7*t-.65),curlsR=.52*Math.Sin(1.7*t-1.5);
        double flick=.58*Math.Sin(t*tailSpeed*(love?3:1.66));
        double tailAngle=(snooze?.115:love?.24:.195)*flick;
        double peekOut=peek?10*slow:0;
        double push=.5-.5*Math.Cos(t*5.6);
        double bite=t%2.45;
        double raise=Ramp(.12,.76,bite)*(1-Ramp(1.02,1.62,bite));
        double chew=Ramp(.96,1.38,bite)*(1-Ramp(2.18,2.44,bite))*(.5+.5*Math.Sin(17*t));
        // Mouth coordinates in the original cell, before head/cheek motion.
        bool talking=mouth>0&&p==Pose.Float;
        const double mx=261,my=226;
        double headX=peek?284:think?241:love||meal?240:255;
        double headY=peek?224:think?193:meal?212:220;
        double roll=(lift?.036*Math.Sin(3*t):think?.018*slow:love?.035*attention:.018*slow)+lookX*.015;
        double glance=lookX*6+peekOut;
        double nod=lookY*4-2.4*air+(meal?6*raise+1.5*chew:love?-5*push:think?2.6*attention:0);
        if(think&&Still)roll=glance=nod=fluff=curlsL=curlsR=flick=tailAngle=air=0;
        if(p==Pose.Float){
            // Let pupils track the pointer independently. Keep face landmarks
            // stationary even in the optional breathing mode.
            glance=roll=nod=attention=slow=0;
            double cycle=t%9;
            double wind=Still?0:Ramp(0,1.1,cycle)*(1-Ramp(2.1,3.6,cycle));
            air=Still?0:.42*Math.Sin(t*1.2);
            curlsL=wind*.30*Math.Sin(1.65*cycle);
            curlsR=wind*.30*Math.Sin(1.65*cycle-.6);
            fluff=wind*2*Math.Sin(1.65*cycle);
            flick=wind*Math.Sin(1.72*cycle)*.48;
            tailAngle=.11*flick;
        }
        double press=Impulse(t-TouchAt),follow=Impulse(t-TouchAt-.085);
        if(lift){roll-=Pull*.15;curlsL-=Pull*1.8;curlsR-=Pull*1.5;tailAngle+=Pull*.29;}
        if(p==Pose.Float){
            nod+=Impulse(t-LandAt)*25;fluff-=Impulse(t-LandAt-.09)*16;
            tailAngle-=Impulse(t-LandAt-.14)*.33;
        }
        if(TouchZone==0){nod+=17*press;fluff+=19*follow;roll+=.07*follow;}
        if(TouchZone==1){roll-=.13*press;glance+=8*follow;}
        if(TouchZone==2){tailAngle+=.55*press;curlsR+=1.6*follow;}
        if(TouchZone==3){attention+=1.5*press;nod+=7*follow;}
        double heart=Math.Sin(t*4.2);
        double skirt=p==Pose.Float?air*.3:Math.Sin(t*2.7-2);
        for(int row=0;row<Nodes;row++)for(int col=0;col<Nodes;col++){
            double x=col*Cell,y=row*Cell,dx=0,dy=0;
            if(snooze){
                // Face and back rise with a long breath. Pillow and knees stay grounded.
                double chest=Patch(x,y,228,228,218,134);
                double rise=1-Ramp(232,337,y);
                dy=-air*(3.9*chest+1.6*rise);
                dx=1.6*air*Patch(x,y,319,267,99,85);
                dy+=fluff*.42*Patch(x,y,75,121,74,62);
                dx+=3*curlsL*Patch(x,y,97,338,85,80);
                double tail=Ramp(335,410,x)*(1-Ramp(219,334,y));
                dx-=tailAngle*(y-293)*tail;dy+=tailAngle*(x-407)*tail;
                dy+=6*flick*tail;
                dx+=3*air*Patch(x,y,199,335,45,36);
            }else{
                // The neck fades into shoulder and waist. Neither shoe receives head motion.
                double head=(1-Ramp(213,317,y))*(peek?1-Ramp(196,266,y)*Ramp(308,360,x):1);
                // End head influence at the shoulder; long curls and tail have their own joints.
                if(!peek)head*=1-Ramp(210,272,y)*Ramp(291,359,x);
                dx+=head*(glance-(y-headY)*roll);dy+=head*(nod+(x-headX)*roll);
                dy-=3.6*air*Patch(x,y,headX,278,96,93);
                double strand=Patch(x,y,peek?155:think?130:love?130:153,41,88,58);
                dx+=fluff*.75*strand;dy+=fluff*strand;
                double left=Patch(x,y,peek?173:119,328,92,116);
                double right=Patch(x,y,think?362:366,285,78,104);
                dx+=left*(10*curlsL-3.3*air);dy+=left*4*curlsR;
                if(!peek){dx+=right*(9*curlsR+2*air);dy-=right*4*curlsL;}
                // Secondary action at the hem, fading to zero above the feet.
                dx+=skirt*3.4*Patch(x,y,246,376,124,33);
                // Tail has its own hinge, mirrored on the peeking drawing.
                double tx=peek?173:350,side=peek?-1:1;
                double wt=Ramp(-9,81,(x-tx)*side)*(1-Ramp(428,455,y))*Ramp(225,315,y);
                dx-=side*tailAngle*(y-395)*wt;
                dy+=side*tailAngle*(x-tx)*wt;
                dy+=4.8*flick*wt;
                if(p==Pose.Hug){
                    double reach=Patch(x,y,149,266,58,48)+Patch(x,y,365,266,58,48);
                    dy+=7*attention*reach;dx-=.08*(x-256)*air*reach;
                }else if(p==Pose.Shy){
                    dy+=6*push*head;dx+=4*slow*head;dy+=5*air*Patch(x,y,330,313,39,38);
                }else if(love){
                    double hands=Patch(x,y,243,275,77,45);
                    dy-=hands*(11*push-2);dx+=(x-243)*hands*.09*push;
                    double hearts=Patch(x,y,410,142,60,85);
                    dx+=hearts*(3.5*heart);dy-=hearts*(10*heart+nod);
                    dy+=(y-227)*.2*push*Patch(x,y,240,226,24,22);
                }else if(meal){
                    // Lift the chopstick tips, follow with the wrist, then close and chew.
                    double sticks=Patch(x,y,200,240,87,32);
                    double wrist=Patch(x,y,171,253,44,42);
                    dy-=sticks*(5+10*Ramp(158,235,x))*raise+wrist*4*raise;
                    dx+=sticks*6.5*raise;
                    double bowl=Patch(x,y,244,299,73,58);
                    dy-=bowl*(4*raise+2*air);
                    double biteMask=Patch(x,y,242,211,32,23);
                    dy-=(y-211)*biteMask*(.63*(1-raise)+.18*chew);
                    dx+=(x-242)*.075*chew*Patch(x,y,242,211,80,42);
                }else if(think){
                    double finger=Patch(x,y,242,242,47,53);
                    dy-=finger*5*attention;dx+=finger*3*slow;
                    double spark=Patch(x,y,362,74,42,45);
                    dx+=spark*(x-362)*.2*heart;dy+=spark*(y-74)*.2*heart;
                }else if(peek){
                    double grip=Patch(x,y,355,255,37,46);
                    double lockX=Ramp(315,351,x)*Ramp(201,231,y);
                    dx=dx*(1-lockX)-lockX*(10-7*Ramp(250,278,y));
                    dy+=2*attention*grip;
                }else{
                    // Fingers fidget a little, independently from the chest.
                    dy+=2.8*attention*Patch(x,y,251,335,44,33);
                    dx+=2.6*slow*Patch(x,y,265,333,26,34);
                    if(lift){
                        dx+=(12*curlsL-19*Pull)*Patch(x,y,251,424,110,75);
                        dy+=Math.Sin(t*10)*9*(Patch(x,y,229,434,37,62)-Patch(x,y,280,434,37,62));
                        dy+=.08*(x-258)*air*Patch(x,y,258,432,100,64);
                    }
                }
                if(!lift&&y>=408&&x>=190&&x<=316){dx=0;dy=0;}
            }
            // Straighten the diagonal cut of the dress at the wall. This is
            // independent of eye/hand motion and applied before mirroring.
            if(peek)dx+=Math.Min(23,Math.Max(0,(y-270)*.13));
            if(talking||expression=="surprise"&&p==Pose.Float){
                double px=x-dx-mx,py=y-dy-my;
                double u=px*.97-py*.24,v=py*.97+px*.24;
                double mask=Patch(u,v,0,0,24,20);
                double shape=(talking?Math.Min(1,mouth)*.27:0)+(expression=="surprise"?.14:0);
                dx+=mask*(u*.11*shape+v*.24*shape);
                dy+=mask*(v*.97*shape);
            }
            int i=row*Nodes+col;
            mapX[i]=(int)Math.Round((x-dx)*Fixed);mapY[i]=(int)Math.Round((y-dy)*Fixed);
        }
    }
    void Raster(uint[] pixels){
        for(int y=0;y<Size;y++){
            int pos=y*Size;
            int top=y/Cell*Nodes;
            int f=y%Cell,g=Cell-f;
            int u=(g*mapX[top]+f*mapX[top+Nodes])/Cell;
            int v=(g*mapY[top]+f*mapY[top+Nodes])/Cell;
            for(int c=1;c<Nodes;c++){
                int i=top+c;
                int endU=(g*mapX[i]+f*mapX[i+Nodes])/Cell;
                int endV=(g*mapY[i]+f*mapY[i+Nodes])/Cell;
                int du=(endU-u)/Cell,dv=(endV-v)/Cell;
                if(du==Fixed&&dv==0&&u==(c-1)*Cell*Fixed&&v==y*Fixed){
                    for(int j=0;j<Cell;j++){surface[pos]=pixels[pos];pos++;}
                }else{
                    for(int j=0;j<Cell;j++){
                        surface[pos++]=Sample(pixels,u,v);
                        u+=du;v+=dv;
                    }
                }
                u=endU;v=endV;
            }
        }
    }
    internal BitmapSource RenderCel(uint[] pixels,Pose p,double t,double tailSpeed,double gaze,double age,double left,double mouth,double lean=0){
        // The new drawings have different registration than the old rig. Never warp
        // the eyes/chopsticks with its old masks. Only add secondary movement.
        bool wall=p==Pose.Hide;
        double wave=.55*Math.Sin(1.8*t*tailSpeed),swing=.5*Math.Sin(1.55*t-.4);
        double breath=.45*Math.Sin(t*1.4);
        bool cheer=p==Pose.Cheer;
        bool arms=p==Pose.Hug||p==Pose.Love||cheer;
        double hold=Ramp(.25,.65,age)*Ramp(.08,.53,left);
        double reach=hold*(.5+.18*Math.Cos((age-.76)*2.3));
        double tilt=hold*.018*Math.Sin(1.6*age-.8);
        double nod=Impulse(t-TouchAt)*11;
        double chew=p==Pose.Lunch?Reels.Chew(age,left):0;
        double phase=(age-.36)*2*Math.PI/CheerPeriod;
        double pump=cheer?hold*Math.Sin(phase):0;
        double bounce=cheer?hold*Math.Sin(2*phase-.75):0;
        if(cheer){
            tilt=hold*.016*Math.Sin(phase-.58);
            nod+=bounce*1.4;
            wave+=hold*.25*Math.Sin(phase-1.2);
        }
        double lag=.55*Math.Sin(1.8*t*tailSpeed-.78);
        if(wall&&Still)wave=swing=breath=lag=gaze=0;
        for(int row=0;row<Nodes;row++)for(int col=0;col<Nodes;col++){
            double x=col*Cell,y=row*Cell;
            double tail=Patch(x,y,wall?133:440,wall?348:325,85,116);
            double strand=Patch(x,y,wall?214:167,38,82,48);
            double hair=Patch(x,y,wall?203:115,321,64,100);
            double chest=(1-Ramp(308,438,y))*Ramp(10,125,y);
            double lockHand=wall?1-Ramp(325,391,x):1;
            double dx=(hair*5*swing+strand*6*wave+tail*2*wave+(wall?gaze*8*chest:0))*lockHand;
            double dy=(8*wave*tail+4*swing*strand+chest*2.8*breath)*lockHand;
            // Rotate around the neck, not the canvas. Shoulders push forward
            // independently; the heart pose keeps both fingertips together.
            if(arms){
                double head=(1-Ramp(209,274,y))*Ramp(0,32,y);
                dx-=(y-225)*tilt*head;
                dy+=((x-253)*tilt+nod)*head;
                if(cheer){
                    // Alternating fists, each with a separate forearm. The
                    // shoulders follow the beat, but the skirt and shoes stay put.
                    double a=Patch(x,y,205,281,53,58),b=Patch(x,y,314,281,53,58);
                    dy+=11*pump*(b-a)+(bounce-hold*2)*(a+b);
                    dx+=(2*hold+1.5*pump)*(b-a);
                    dy+=bounce*Patch(x,y,256,322,117,63);
                    dx+=hold*2*Math.Sin(phase-.84)*hair;
                }else if(p==Pose.Hug){
                    double hand=Patch(x,y,101,276,83,65)-Patch(x,y,404,276,83,65);
                    dx-=hand*reach*9;
                    dy-=Math.Abs(hand)*reach*11;
                }else dy-=reach*6*Patch(x,y,258,269,98,58);
                // The drawn cels already have their own facial expressions.
            }else if(wall){
                dy+=lockHand*chest*(nod+2*gaze);
                // Follow the head registration, not the fingertips on the wall.
                double head=(1-Ramp(208,355,y))*(1-Ramp(387,461,x))*(1-Ramp(198,257,y)*Ramp(337,397,x));
                dx+=lean*head;
                dy+=lean*.12*head;
            }else{
                // Loose curls follow the bite without bending the chopsticks.
                dx+=Patch(x,y,378,284,52,121)*lag*5;
                if(chew!=0){
                    double jaw=Patch(x,y,258,235,92,35);
                    dy+=4.2*chew*jaw;
                    dx+=(x-258)*.063*chew*jaw;
                    dy+=1.9*chew*Patch(x,y,252,155,135,95);
                }
            }
            dy+=tail*lag*4*Ramp(250,385,y);
            if(y>=454)dx=dy=0;
            int k=row*Nodes+col;
            mapX[k]=(int)Math.Round((x-dx)*Fixed);mapY[k]=(int)Math.Round((y-dy)*Fixed);
        }
        Raster(pixels);
        image.WritePixels(new Int32Rect(0,0,Size,Size),surface,Size*4,0);
        return image;
    }
    internal BitmapSource Render(Pose p,double t,double lx,double ly,double tailSpeed=1,double mouth=-1,string expression="normal"){
        Cage(p,t,lx,ly,tailSpeed,mouth,expression);
        Raster(AnimateEyes(p,t,lx,ly,expression));
        image.WritePixels(new Int32Rect(0,0,Size,Size),surface,Size*4,0);
        return image;
    }
}
}


