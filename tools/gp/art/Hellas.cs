using Era.Io;

sealed partial class Model
{
    public static bool Infantry(string k) => k[..2] is "gs" or "gt" or "gk" && !k.EndsWith("_cav") && !k.EndsWith("_gen");
    void Aspis(MeshTier t)
    {
        // 大圆盾正面的专用 UV 区。近中景用部件号 240–242 区分盾纹，其余档保留烘焙颜色。
        byte stamp = id switch { "gs_spa"=>240, "gt_sac"=>241, "gk_hop"=>242, _=>(byte)0 };
        if (stamp==0) return;
        if (id is "gs_spa" or "gt_sac" && t.Name is "k0" or "k1") {
            // 母本中心另嵌了小铜圈，横穿新盾徽。只移除手骨上这件金属装饰。
            var m=new Kit(t);
            m.Drop(i=>m.Bone(i)==8 && m.M[4*i+3]==0 && m.C[4*i]==0xa5 &&
                m.C[4*i+1]==0x74 && m.C[4*i+2]==0x3f && m.P[i].X>.6f);
            m.Finish();
        }
        for (int i=0; i<t.Verts; i++)
            if (t.J[i*4]==8 && t.M[i*4+3]==255 && t.U[2*i]>.85f*65535 && t.U[2*i+1]>.60f*65535 && t.U[2*i+1]<.745f*65535)
                t.M[i*4+3]=stamp;
    }
    public void Outfit(MeshTier t)
    {
        if (id is "gk_hop" or "gs_hop" or "gt_hop" or "gs_spa" or "gt_sac") {
            Helmet(t);
            Armour(t);
            Clothing(t);
            Aspis(t);
        } else LightKit(t);
    }
}
