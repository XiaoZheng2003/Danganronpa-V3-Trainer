using System;
using System.Globalization;

namespace V3Studio
{
    // Odds are integer permille. The game's separate multiplier for unowned
    // cards is not the denominator and is not a fourth rarity.
    internal sealed class DrawOdds
    {
        internal readonly int Level,N,S,U,Single,Ten;
        private DrawOdds(int level,int n,int s,int u,int single,int ten)
        {
            Level=level;N=n;S=s;U=u;Single=single;Ten=ten;
        }
        internal string Label=>"Lv."+Level;
        internal static string Percent(int weight)=>(weight/10m).ToString("0.0",CultureInfo.InvariantCulture)+"%";
        internal static bool Same(DrawOdds a,DrawOdds b)=>ReferenceEquals(a,b) ||
            (a!=null && b!=null && a.Level==b.Level && a.N==b.N && a.S==b.S && a.U==b.U && a.Single==b.Single && a.Ten==b.Ten);

        internal static DrawOdds Create(int level,int n,int s,int u,int single,int ten)
        {
            if(level<1 || level>10 || n<0 || n>1000 || s<0 || s>1000 || u<0 || u>1000 || n+s+u!=1000
                || single<1 || ten<1 || single>999999999 || ten>999999999)return null;
            return new DrawOdds(level,n,s,u,single,ten);
        }
        internal static DrawOdds Read(byte[] data,int at)
        {
            if(data==null || at<0 || at>data.Length-28)return null;
            int Get(int i)=>BitConverter.ToInt32(data,at+4*i);
            int index=Get(0);
            // Suppress the temporary 100/0/0 initialization row and ticket-only rates.
            if(index<0 || index>=10 || Get(1)<=0 || Get(1)>=1000)return null;
            return Create(index+1,Get(1),Get(2),Get(3),Get(5),Get(6));
        }

        // Only for a labeled estimate from an offline or hub floor record.
        // Active snapshots and historical receipts never use this fallback.
        private static readonly int[,] Standard={
            {0,990,10,0,100}, {11,970,30,0,120}, {21,930,70,0,150}, {31,850,145,5,200},
            {41,750,240,10,280}, {51,620,330,50,360}, {61,520,380,100,450},
            {71,450,400,150,550}, {81,400,400,200,700}, {91,340,330,330,900}
        };
        internal static DrawOdds Estimate(int floor)
        {
            if(floor<0 || floor>101)return null;
            int i=9;
            while(i>0 && floor<Standard[i,0])i--;
            return Create(i+1,Standard[i,1],Standard[i,2],Standard[i,3],Standard[i,4],Standard[i,4]*10);
        }
    }
}
