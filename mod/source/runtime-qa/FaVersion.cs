using System.Text.RegularExpressions;
namespace FreedomArrow;
// Order of Freedom Arrow versions: 0.9.15 < 0.9.16-dev.9 < 0.9.16-rc.4 < 0.9.16 < 0.9.16b < 0.9.16c < 1.0.0-dev.9 < 1.0.0. No game types.
public static class FaVersion
{
    static readonly Regex Form=new(@"^\s*v?(\d+(?:\.\d+)*)([a-z]?)(?:-([a-z]+)\.?(\d*))?",RegexOptions.IgnoreCase);
    static long[] Key(string v)
    {
        var m=Form.Match(v??"");var k=new long[8];if(!m.Success)return k;
        var n=m.Groups[1].Value.Split('.');for(int i=0;i<4&&i<n.Length;i++)long.TryParse(n[i],out k[i]);
        if(m.Groups[2].Length>0)k[4]=char.ToLowerInvariant(m.Groups[2].Value[0])-'a'+1;
        k[5]=m.Groups[3].Value.ToLowerInvariant() switch{""=>3,"rc"=>2,"dev"=>1,_=>0};
        long.TryParse(m.Groups[4].Value,out k[6]);return k;
    }
    public static int Compare(string a,string b)
    {
        var x=Key(a);var y=Key(b);for(int i=0;i<x.Length;i++)if(x[i]!=y[i])return x[i].CompareTo(y[i]);return 0;
    }
}
