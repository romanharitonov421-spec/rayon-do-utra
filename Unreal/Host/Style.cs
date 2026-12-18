namespace Rayon;

public sealed record Style(string Tint,string Suit,string[] Gear)
{
    // One helmet and one skeleton. Hardpoints and finish vary with the authorised uniform.
    public static Style From(Uniform u)
    {
        if(u==null)return null;
        var list=new List<string>();
        var o=u.Look;
        var d=u.Decor;
        if(o.Model>0)list.Add("model"+o.Model);
        if(o.Pack>0)list.Add("pack"+o.Pack);
        if(o.Helmet>0)list.Add("helmet"+o.Helmet);
        if(o.Shoulder>=1)list.Add("pauldron1");
        if(o.Shoulder>=2)list.Add("pauldron2");
        if(u.Rank>=2)list.Add("rank"+u.Rank);
        if(u.Badge>0)list.Add("badge"+u.Badge);
        if(u.Job>0 && d.Kit==0)list.Add("job"+u.Job);
        if(d.Regalia>0)list.Add("dress"+d.Regalia);
        if(d.Medal>0)list.Add("medal"+d.Medal);
        if(d.Finish>0)list.Add("finish"+d.Finish);
        if(u.Division>0)list.Add("division"+u.Division);
        if(u.Stripe>=0)list.Add("stripe"+u.Stripe+"_"+u.Mark);
        if(u.Face>0)list.Add("optic"+u.Face);
        if(u.Rig>0)list.Add("rig"+u.Rig);
        if(d.Trim>0)list.Add("trim"+d.Trim);
        string accent=o.Paint switch {0=>"fd9d49",1=>"55dbcf",2=>"8bceff",3=>"fc5d74",_=>"ba88ff"};
        return new(accent,u.Suit switch {1=>"8798ae",2=>"f4f4f2",_=>"ffffff"},list.ToArray());
    }
}
