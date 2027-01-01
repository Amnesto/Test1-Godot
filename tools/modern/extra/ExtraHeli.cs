using System;
using J=System.Text.Json.Nodes.JsonNode;
using V=System.Numerics.Vector3;
using static System.Math;

public sealed partial class ExtraArt
{
    // 尾梁、轮架和动力舱随机身，桨叶单独使用局部旋转轴。
    void Rotor(J row)
    {
        bool tail=(string)row[0]=="t";double r=(double)row[4],w=(double)row[6];int n=(int)row[5];
        V h=tail?P(.024,0,0):P(0,.033,0);
        Tube(-h*4,h*3,w*.601,steel,.773);
        for(int i=0;i<n;i++)
        {
            double a=i*Tau/n;
            V f=tail?P(0,Cos(a),Sin(a)):P(Sin(a),0,Cos(a)), l=tail?P(0,-Sin(a),Cos(a)):P(Cos(a),0,-Sin(a));
            V b=f*(float)(r*.147),e=f*(float)r;
            Tube(f*.036f,b*1.27f,w*.186,edge);
            if(high)Tube(f*.143f+h*1.3f,b*.87f-l*.05f,w*.054,grey);
            Plate(b-l*(float)(w*.53),b+l*(float)(w*.41),e+l*(float)(w*.386),e-l*(float)(w*.474),h,steel);
            if(high)Plate(e*.943f-l*(float)(w*.46),e*.943f+l*(float)(w*.38),e*.972f+l*(float)(w*.384),
                e*.972f-l*(float)(w*.456),h*1.064f,light);
        }
    }
    void Helicopter(bool large)
    {
        double w=large?1.081:.845,low=large?.6:.533,roof=large?2.741:2.074,
            mid=(low+roof)/2,half=(roof-low)/2,front=large?4.518:2.97,cabin=large?2.376:.748,
            rear=large?-3.74:-1.81,boom=large?-9.08:-6.352,tip=large?3.641:1.972,hub=large?4.094:2.927;
        Fuselage(0,-1,(boom,mid+.307,.123,.138),(rear-.63,mid+.149,.374,.433),
            (rear+.204,mid,.78*w,half*.86),(-.861,mid,w,half),(.442,mid,w,half),(cabin,mid,w,half));
        Fuselage(0,glass,(cabin,mid,w,half),(front-1.147,mid,.965*w,half*.958),
            (front-.442,mid-.18,w*.807,half*.671),(front-.164,mid-.262,w*.584,half*.451),(front,mid-.349,.096,.107));
        Fuselage(0,-1,(rear+.32,low+.34,w*.641,.262),(cabin,low+.23,w*.834,.279),
            (front-.381,low+.327,w*.608,.162),(front-.1,low+.394,.196,.066));
        V[] frame=[P(0,roof+.022,cabin),P(0,mid+half*.97,front-1.147),P(0,mid-.18+half*.684,front-.442),
            P(0,mid-.262+half*.469,front-.164),P(0,mid-.30,front+.023)];
        for(int i=1;i<frame.Length;i++)Tube(frame[i-1],frame[i],.032,green);
        if(large)
        {
            foreach(int s in sides)
            {
                Fuselage(s*.441,-1,(-2.161,2.66,.184,.246),(-1.431,2.868,.487,.458),
                    (.768,2.936,.481,.431),(1.697,2.749,.231,.231));
                Rail(s*.441,3.028,1.101,.259,.535,steel);
                Rail(s*.441,3.028,1.369,.198,.027,black);
                Rail(s*.511,2.967,-1.884,.226,.753,steel);
                Rail(s*.511,2.967,-2.264,.195,.032,black);
                Box(s*1.013,1.226,-1.633,.476,.579,1.852);
                Box(s*1.008,1.702,.3,.104,1.454,1.799,steel);
                Box(s*1.064,1.702,.301,.04,1.364,1.733,dark);
                Box(s*1.087,1.229,-.061,.052,.441,.929,edge);
                Box(s*1.093,1.893,-.071,.057,.689,.952,blue);
                for(int i=0;i<3;i++)
                {
                    double z=-1.041-.679*i;
                    Box(s*w*.963,1.793,z,.089,.564,.517,edge);
                    Box(s*w*1.007,1.793,z,.053,.491,.444,blue);
                }
            }
        }
        else
        {
            Fuselage(0,steel,(-2.126,2.083,.266,.214),(-1.416,2.232,.402,.393),(-.152,2.149,.355,.336));
            Rail(0,2.243,-1.948,.232,.713,steel);
            Rail(0,2.243,-2.319,.187,.038,black);
            foreach(int s in sides)
            {
                Box(s*.831,1.472,-.039,.047,.77,1.155,blue);
                Box(s*.842,1.461,-.101,.042,.79,.04,green);
                Tube(P(s*.527,1.196,.149),P(s*1.737,.917,.103),.053,steel);
                Tube(P(s*.59,.786,-.307),P(s*1.471,.938,.103),.036,edge);
                for(int j=0;j<2;j++)
                {
                    double x=s*(1.151+j*.496);
                    Box(x,.943,.103,.147,.127,.328,steel);
                    Rail(x,.79,.159,.101,1.047,edge);
                    Rail(x,.79,.741,.094,.137,dark,.151);
                    Box(x,.79,-.23,.382,.022,.207,steel);
                    Box(x,.79,-.231,.023,.387,.203,steel);
                }
            }
        }
        Tube(P(0,roof-.062,0),P(0,hub-.046,0),.206,steel,.546);
        Up(0,hub-.431,0,.285,.133,grey);
        foreach(int s in sides)
        {
            Tube(P(0,hub-.19,0),P(s*.29,roof,.356),.023,dark);
            Tube(P(s*w*.737,mid+half*.692,cabin),P(s*w*.712,mid+half*.613,front-1.132),.038,green);
            Tube(P(s*w*.712,mid+half*.613,front-1.132),P(s*w*.847,mid-.34,front-.536),.039,green);
            Tube(P(s*w*.695,mid+.627*half,cabin),P(s*w*.941,mid-.429,cabin),.042,green);
            Tube(P(s*.551,mid-.569,front-.247),P(s*.191,mid+.581*half,front-.747),.033,steel);
            // 双轮式主轮架与转向前轮。
            double z=large?-1.594:-.751,rr=large?.301:.225,x=large?1.209:.951;
            Tube(P(.568*s,low+.303,z-.31),P(x*s,rr,z),.059,steel);
            Tube(P(.847*s,mid-.124,z+.083),P(x*s,rr,z),.069,edge);
            Tyre(s*x,rr,z,rr,large?.222:.137);
            if(large)Tyre(s*(x-.232),rr,z,rr,.219);
            if(high)Rail(s*(w+.047),low+.062,.128,.03,1.541,grey);
            Plate(P(.137*s,mid+.203,boom+1.268),P(1.464*s,mid+.222,boom+1.004),
                P(1.386*s,mid+.224,boom+.492),P(.126*s,mid+.221,boom+.563),P(0,.038,0));
            if(!large)Box(s*1.325,mid+.242,boom+.79,.047,.729,.508,edge);
        }
        double nose=front-1.03,small=large?.267:.183;
        Tube(P(0,low+.169,nose-.14),P(0,small,nose),.077,steel);
        Tyre(0,small,nose,small,.204);
        Plate(P(0,mid+.049,boom+1.069),P(0,tip+.296,boom+.312),P(0,tip+.296,boom-.344),
            P(0,mid-.048,boom-.279),P(.101,0,0));
        Tube(P(0,tip,boom),P(.329,tip,boom),.099,steel);
        Tube(P(0,mid,boom),P(0,mid-.92,boom-.402),.029,dark);
        foreach(int s in sides)Stripe(s*.103,tip-.16,boom,.412,false);
    }
    void Tyre(double x,double y,double z,double r,double w)
    {
        Tube(P(x-w*.5,y,z),P(x+w*.5,y,z),r,tire);
        Tube(P(x-w*.54,y,z),P(x+w*.54,y,z),r*.53,grey);
        if(high)Tube(P(x-w*.56,y,z),P(x+w*.56,y,z),r*.26,steel);
    }
}
