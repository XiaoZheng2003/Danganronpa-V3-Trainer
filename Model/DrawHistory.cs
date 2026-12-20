using System;
using System.Collections.Generic;
using System.Linq;

namespace V3Studio
{
    internal sealed class Pull
    {
        internal readonly int Id,Rank;
        internal readonly bool Repeat;
        internal Pull(int id,int rank,bool repeat){Id=id;Rank=rank;Repeat=repeat;}
        internal string Name=>Catalog.Name(Id);
        internal string Grade=>Catalog.Ranks[Rank];
        internal bool Valid=>Catalog.People.ContainsKey(Id) && Rank>=0 && Rank<3;
    }

    internal sealed class DrawBatch
    {
        // Tender 0 is G, 1 and 2 are single S and U tickets.
        internal Guid Id;
        internal DateTime When;
        internal bool Rpg;
        internal int Tender,Cost,Remaining;
        internal DrawOdds Odds;
        internal Pull[] Cards;
        internal KeyValuePair<int,int>[] Materials;
        internal bool Valid=>Cards!=null && (Cards.Length==1 || Cards.Length==10) && Cards.All(x=>x.Valid)
            && Materials!=null && Materials.Length<=Cards.Length
            && Materials.All(x=>Catalog.Items.TryGetValue(x.Key,out var item) && item.Kind==6 && x.Value>0 && x.Value<=9999)
            && Materials.Select(x=>x.Key).Distinct().Count()==Materials.Length;
        internal bool Receipt=>Valid && Id!=Guid.Empty && When.Kind==DateTimeKind.Utc
            && When.Year>=2017 && When.Year<2200 && Remaining>=0 && Remaining<=999999999
            && ((Tender==0 && Cost>0 && Cost<=999999999)
            || ((Tender==1 || Tender==2) && Cost==1 && Cards.Length==1 && Cards[0].Rank==Tender));
        internal int NewCount=>Cards.Count(c=>!c.Repeat);
        internal string Currency=>Tender==0?"G":Tender==1?Locale.T("S 券"):Locale.T("U 券");
        internal string Type=>Cards.Length==1?Locale.T("单抽"):Locale.T("十连");
        internal string Mode=>Rpg?Locale.T("绝望迷宫"):Locale.T("培育计划");
        internal bool SameRoll(DrawBatch other)=>other!=null && Cards.Length==other.Cards.Length &&
            Cards.Zip(other.Cards,(a,b)=>a.Id==b.Id && a.Rank==b.Rank && a.Repeat==b.Repeat).All(x=>x)
            && Materials.SequenceEqual(other.Materials);
    }

    internal sealed class DrawSample
    {
        internal long Machine,Task;
        internal bool Rpg,Unsynced;
        internal int Phase,G,S,U,Single,Ten;
        internal DrawOdds Odds;
        internal DrawBatch Result;
        internal bool Idle=>Phase==4;
        internal bool Settled=>Phase>=18 && Phase<=30;
        internal bool SameOwner(DrawSample other)=>other!=null && Machine==other.Machine && Task==other.Task && Rpg==other.Rpg;
        internal static DrawSample Parse(byte[] raw,long machine,long task,bool rpg)
        {
            if(raw==null || raw.Length<0x188)return null;
            int Get(int at)=>BitConverter.ToInt32(raw,at-0x44);
            var s=new DrawSample{Phase=raw[0],Machine=machine,Task=task,Rpg=rpg,G=Get(0x50),S=Get(0x54),U=Get(0x58),
                Single=Get(0x70),Ten=Get(0x74),Odds=DrawOdds.Read(raw,0x5C-0x44)};
            if(s.G<0 || s.G>999999999 || s.S<0 || s.U<0 || s.Phase>40)return null;
            int count=Get(0x7C),reveal=Get(0x80),n=Get(0x150);
            if((!s.Settled && !s.Idle) || (count!=1 && count!=10) || n<0 || n>count
                || reveal<0 || reveal>count || (s.Idle && reveal!=count))return s;
            var batch=new DrawBatch{Rpg=rpg,Cards=new Pull[count],Materials=new KeyValuePair<int,int>[n]};
            for(int i=0;i<count;i++)
            {
                int dup=Get(0x128+4*i);
                if(dup!=0 && dup!=1)return s;
                batch.Cards[i]=new Pull(Get(0x88+4*i),Get(0xB0+4*i),dup==1);
            }
            for(int i=0;i<n;i++)batch.Materials[i]=new KeyValuePair<int,int>(Get(0x154+4*i),Get(0x17C+4*i));
            if(batch.Valid)s.Result=batch;
            return s;
        }
    }

    internal sealed class DrawTracker
    {
        private DrawSample start;
        private bool leaving;
        internal DrawBatch Previous {get;private set;}
        internal void Reset(){start=null;leaving=false;Previous=null;}
        // A result can remain in RAM long after the animation. Count only one
        // observed purchase per visit to the selection menu. An identical pull
        // with a second payment is still a separate receipt.
        internal DrawBatch Observe(DrawSample sample,DateTime utc)
        {
            if(sample==null || sample.Unsynced){Reset();return null;}
            if(!sample.SameOwner(start))
            {
                Reset();
                if(sample.Idle)start=sample;
                Previous=sample.Result;return null;
            }
            if(sample.Idle && start.Odds!=null && sample.Odds!=null && !DrawOdds.Same(start.Odds,sample.Odds))
            {
                // Never carry a debit baseline across a new machine tier.
                start=sample;leaving=false;Previous=null;return null;
            }
            if(!sample.Idle)leaving=true;
            if(!sample.Idle && !sample.Settled)return null;
            var batch=sample.Result;
            if(batch==null){if(sample.Idle){start=sample;leaving=false;}return null;}
            int g=start.G-sample.G,s=start.S-sample.S,u=start.U-sample.U;
            int price=batch.Cards.Length==1?start.Single:start.Ten;
            bool gold=price>0 && price==g && s==0 && u==0;
            bool ticket=g==0 && (s==1 && u==0 || u==1 && s==0) && batch.Cards.Length==1;
            bool changed=leaving || !batch.SameRoll(start.Result);
            DrawBatch record=null;
            if(changed && (gold || ticket))
            {
                // Capture the pre-payment G odds. A ticket can temporarily replace
                // the draw weights, and the user may level up before viewing history.
                record=new DrawBatch{Id=Guid.NewGuid(),When=utc,Rpg=sample.Rpg,Cards=batch.Cards,Materials=batch.Materials,
                    Odds=start.Odds,
                    Tender=gold?0:s==1?1:2,Cost=gold?g:1,Remaining=gold?sample.G:s==1?sample.S:sample.U};
                if(!record.Receipt)record=null;
            }
            if(record!=null || sample.Idle)
            {
                start=sample;leaving=false;
                if(record!=null)Previous=null;
            }
            return record;
        }
    }
}
