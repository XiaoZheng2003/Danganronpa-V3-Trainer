using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using static V3Studio.GameData;
using static V3Studio.GameLink;

namespace V3Studio
{
    internal static partial class Verifier
    {
        // Synthetic sample. The last receipt can stay accessible in idle state.
        internal static byte[] RawDraw(int phase,int count,int g,int s=2,int u=2,int rank=0,int id=0)
        {
            var raw=new byte[0x188];
            void Put(int at,int n)=>Buffer.BlockCopy(BitConverter.GetBytes(n),0,raw,at-0x44,4);
            Put(0x44,phase);Put(0x50,g);Put(0x54,s);Put(0x58,u);
            Put(0x5C,3);Put(0x60,850);Put(0x64,145);Put(0x68,5);Put(0x6C,1000);
            Put(0x70,200);Put(0x74,2000);Put(0x7C,count);Put(0x80,phase==4?count:0);
            int[] ids={129,16,1,111,7,2,16,13,12,11};
            for(int i=0;i<Math.Min(count,10);i++)
            {
                Put(0x88+4*i,id==0?ids[i]:id);Put(0xB0+4*i,count==1?rank:(i==0?2:i%3==1?1:0));
                Put(0x128+4*i,i%3==0?0:1);
            }
            if(count==10)
            {
                Put(0x150,2);
                Put(0x154,2001);Put(0x158,2007);Put(0x17c,4);Put(0x180,2);
            }
            return raw;
        }
        private sealed partial class DungeonFixture
        {
            private long mainBoard;
            private bool ExtraCommand(string op)
            {
                long manager=root+0x70000,scene=manager+0x100,machine=manager+0x200,hud=manager+0x800;
                long story=root+0xA0000,script=story+0xB000;
                if(op=="story-enter")
                {
                    var sample=WithStory(Fixture());mainBoard=P(slot+8);W(slot+8,0);
                    Copy(story,sample.Data,StoryBias,0xAFBC);
                    W(script,image+ScriptTable);W(slot+104,story);W(slot+112,script);
                    return true;
                }
                if(op=="story-change"){I(story+0x2630,777);return true;}
                if(op=="story-leave"){W(slot+8,mainBoard);W(slot+104,0);W(slot+112,0);return true;}
                bool rpg=P(slot+64)!=0;
                long actor=rpg?task:P(P(slot+8)+8),controller=actor+(rpg?0x38:0xB8);
                if(op=="draw-open")
                {
                    W(controller,manager);W(manager,scene);W(manager+8,0);
                    I(actor+(rpg?0x30:0x60),4);
                    W(scene,image+(rpg?RpgCardScene:SuccessCardScene));W(scene+0x38,manager);W(scene+0x40,actor);
                    W(scene+0x48,machine);W(machine,image+CardMachine);W(machine+0x400,hud);
                    W(hud,image+CardMenu);W(hud+0x118,image+CardFont);W(hud+0x130,1);
                    W(slot+88,wallet);I(wallet,2);I(wallet+4,2);I(wallet+8,400000);
                    I(hud+0x150,400000);I(hud+0x154,2);I(hud+0x158,2);
                    Copy(machine+0x44,RawDraw(4,10,400000),0,0x188);
                }
                if(op=="draw-legacy")I(wallet+8,880002);
                if(op=="draw-old"){W(manager+8,scene);W(manager,0);}
                if(op=="draw-active")W(manager,scene);
                if(op=="draw-busy")I(machine+0x44,11);
                if(op=="draw-save")I(machine+0x450,1);
                if(op=="draw-idle"){I(machine+0x44,4);I(machine+0x80,Marshal.ReadInt32((IntPtr)(machine+0x7c)));I(machine+0x450,0);}
                if(op=="draw-debit")
                {
                    Copy(machine+0x44,RawDraw(18,10,398000),0,0x188);
                    I(wallet+8,398000);I(hud+0x150,398000);
                }
                if(op=="draw-one" || op=="draw-two" || op=="draw-ten")
                {
                    int n=op=="draw-ten"?10:1,amount=op=="draw-one"?397800:op=="draw-two"?397600:395600;
                    int id=op=="draw-one"?1:op=="draw-two"?2:0;
                    Copy(machine+0x44,RawDraw(18,n,amount,2,2,id,id),0,0x188);
                    I(wallet+8,amount);I(hud+0x150,amount);
                }
                if(op=="draw-foreign")W(scene+0x40,0);
                if(op=="draw-exit")
                {
                    W(controller,0);I(wallet+8,887901);
                    I(wallet,0);I(wallet+4,0);I(machine+0x450,0);
                }
                return true;
            }
        }
        private static void VerifyGacha(GameLink link,Action<string> send)
        {
            foreach(bool rpg in new[]{true,false})
            {
                if(rpg)send("rpg");
                send("draw-open");
                var a=link.Snapshot();
                Ok(a.InGacha && a.Gacha.Ready && a.Gacha.Rpg==rpg && !a.HasBoard && a.N(Gold)==400000 && !a.GoldMismatch,"active cash");
                Ok(a.Gacha.Odds!=null && a.Gacha.Odds.Level==4 && a.Gacha.Odds.N==850 && a.Gacha.Odds.S==145 &&
                    a.Gacha.Odds.U==5 && a.Gacha.Odds.Single==200,"active odds do not come from the floor estimate");
                var tracker=new DrawTracker();
                Ok(tracker.Observe(link.ReadDraw(),DateTime.UtcNow)==null && tracker.Previous.Cards.Length==10,"buffered batch excluded");
                var b=a.Copy();b.SetGold(9123456);
                Ok(Changes.Report(a,b).Count==1 && Changes.Fields(a,b).Count==3,"one cash row, three targets");
                var wrong=b.Copy();wrong.Data[LiveDisplay]^=1;
                Reject(()=>Changes.Fields(a,wrong),"half sync");
                for(int fail=1;fail<=3;fail++)
                {
                    link.SimulatedFailureAfter=fail;
                    Reject(()=>link.Apply(a,b),"cash interruption");
                    Ok(Changes.Equal(link.ReadCurrent().Data,a.Data),"three cash values rolled back");
                }
                link.SimulatedFailureAfter=-1;
                var updated=link.Apply(a,b);
                Ok(!updated.GoldMismatch && link.ReadDraw().G==9123456 && updated.N(LiveWallet)==9123456,"actual spendable gold and HUD");
                link.Revert();
                send("draw-legacy");
                var mismatch=link.ReadCurrent();
                var legacySample=link.ReadDraw();
                Ok(legacySample.Unsynced && legacySample.Odds.Level==4 &&
                    new DrawTracker().Observe(legacySample,DateTime.UtcNow)==null,"unsynced G cannot count a purchase but odds remain available");
                Ok(mismatch.GoldMismatch && mismatch.N(LiveWallet)==880002 && mismatch.N(Gold)==400000,"prior wallet-only edit");
                var repair=mismatch.Copy();repair.SetGold(mismatch.N(LiveWallet));
                Ok(Changes.Report(mismatch,repair).Count==1 && !link.Apply(mismatch,repair).GoldMismatch,"wallet repair");
                Ok(link.Revert().GoldMismatch,"revert restores original mismatch");
                send("draw-open");send("draw-busy");
                Reject(()=>link.Apply(a,b),"confirmation dialog");Reject(()=>link.ReadCurrent().SetGold(3),"busy menu");
                send("draw-idle");send("draw-save");Reject(()=>link.Apply(a,b),"auto save");
                send("draw-idle");send("draw-debit");
                var ten=tracker.Observe(link.ReadDraw(),DateTime.UtcNow);
                Ok(ten!=null && ten.Cards.Length==10 && ten.Cost==2000 && ten.Materials.Length==2,"observed debited ten pull");
                Reject(()=>link.Apply(a,b),"debit happened");
                send("draw-idle");Ok(tracker.Observe(link.ReadDraw(),DateTime.UtcNow)==null,"no double count after reveal");
                send("draw-old");Ok(!link.ReadCurrent().InGacha,"ignore manager history");
                send("draw-active");send("draw-foreign");Reject(()=>link.ReadCurrent(),"machine task changed");
                send("draw-exit");
                if(rpg){send("rpg-shadow");send("rpg-exit");}
            }
            Console.WriteLine("Both machine entrances passed. Verified three balances, stale data, interrupted writes and rollback.");
        }
        internal static DrawSample Sample(int phase,int count,int money,int s=2,int u=2,int rank=0,int id=0)=>
            DrawSample.Parse(RawDraw(phase,count,money,s,u,rank,id),99,100,true);
        private static void CheckHistory(string dir)
        {
            int[] start={0,11,21,31,41,51,61,71,81,91};
            for(int i=0;i<10;i++)
            {
                var r=DrawOdds.Estimate(start[i]);
                Ok(r.Level==i+1 && r.N+r.S+r.U==1000 && r.Ten==r.Single*10,"machine schedule "+i);
                if(i>0)Ok(DrawOdds.Estimate(start[i]-1).Level==i,"floor boundary "+i);
            }
            Ok(DrawOdds.Estimate(101).Level==10 && DrawOdds.Estimate(-1)==null && DrawOdds.Estimate(102)==null,"valid floor range");
            Ok(DrawOdds.Percent(5)=="0.5%" && DrawOdds.Percent(0)=="0.0%" && DrawOdds.Percent(145)=="14.5%","permille precision");
            Ok(DrawOdds.Same(Sample(4,1,200).Odds,DrawOdds.Estimate(31)),"machine level and rates");
            var bad=RawDraw(4,1,100);bad[0x60-0x44]++;
            Ok(DrawSample.Parse(bad,1,2,true).Odds==null && DrawOdds.Read(null,0)==null &&
                DrawOdds.Create(11,500,200,300,20,200)==null && DrawOdds.Create(9,-1,1,1000,20,200)==null,"reject invalid weights and levels");
            var t=new DrawTracker();
            DateTime at=new DateTime(2026,10,11,13,42,15,DateTimeKind.Utc);
            DrawBatch Visit(int phase,int n,int g,int s=2,int u=2,int rank=0,int id=0)=>
                t.Observe(Sample(phase,n,g,s,u,rank,id),at=at.AddSeconds(2));
            Ok(Visit(4,1,9800)==null && t.Previous!=null,"prior pull");
            Ok(Visit(4,1,9600)==null && Visit(11,1,9600)==null && Visit(4,1,9600)==null,"manual edit and cancel");
            var first=Visit(18,1,9400);
            Ok(first!=null && first.Cost==200 && Visit(20,1,9400)==null && Visit(4,1,9400)==null,"charge once");
            var second=Visit(18,1,9200);
            Ok(second!=null && second.SameRoll(first) && first.Id!=second.Id,"identical consecutive paid pulls");
            Visit(4,1,9200);
            var ten=Visit(21,10,7200);
            Ok(ten!=null && ten.NewCount==4 && ten.Cards.Length==10 && ten.Cards[0].Id==129 && ten.Cards[0].Grade=="U","ten results");
            Visit(4,10,7200);
            var ticket=Visit(19,1,7200,1,2,1);
            Visit(4,1,7200,1,2,1);
            var high=Visit(24,1,7200,1,1,2);
            Ok(ticket.Tender==1 && high.Tender==2 && high.Remaining==1 && high.Cost==1,"both ticket types");
            Ok(ten.Odds.Level==4 && ticket.Odds.U==5 && high.Odds.S==145,"saved base odds including ticket pulls");
            t.Reset();
            Visit(4,1,5000);
            var other=Sample(18,1,4800);other.Machine++;
            Ok(t.Observe(other,at)==null,"do not borrow the previous machine balance");
            other=Sample(4,1,4800);other.Machine++;t.Observe(other,at);
            other=Sample(4,1,4600,2,2,2);other.Machine++;other.Odds=DrawOdds.Estimate(51);
            Ok(t.Observe(other,at)==null && ten.Odds.Level==4,"tier change cannot reprice an older batch");
            t.Reset();
            Ok(Visit(18,1,4100)==null && Visit(4,1,4100)==null && Visit(18,1,3900,2,2,0,888)==null,"reconnect and bad IDs excluded");
            Ok(Sample(4,2,10).Result==null && Sample(4,1,10,1,1,4).Result==null,"bad count and rank rejected");
            string multi=Path.Combine(dir,"ownership.tsv");
            var writer=new DrawLog(multi);var reader=new DrawLog(multi);
            int pid=System.Diagnostics.Process.GetCurrentProcess().Id;
            try
            {
                Ok(writer.Claim(pid) && writer.Claim(pid) && !reader.Claim(pid),"only one window records the same machine");
                writer.Add(first);writer.Release();
                Ok(reader.Claim(pid) && reader.Batches.Count==1 && !writer.Claim(pid),"relinquish and load the other recorder's history");
                reader.Add(second);reader.Release();
                Ok(writer.Claim(pid) && writer.Batches.Count==2 && writer.Current.Count==1,"merge across windows and keep this session scope");
            }
            finally{writer.Release();reader.Release();}
            var path=Path.Combine(dir,"history.tsv");
            var log=new DrawLog(path);
            foreach(var item in new[]{first,first,second,ten,ticket,high})log.Add(item);
            Ok(log.Batches.Count==5 && log.Current.Count==5 && log.Warning=="","history persisted");
            File.AppendAllText(path,File.ReadLines(path).First()+"\n"+"bad row\n");
            var read=new DrawLog(path);
            Ok(read.Skipped==2 && read.Batches.Count==5 && read.Current.Count==0 && read.Batches[2].SameRoll(ten),"journal recovery");
            Ok(DrawOdds.Same(read.Batches[2].Odds,ten.Odds),"reload exact historical weights and prices");
            string legacy=Path.Combine(dir,"legacy.tsv");
            string firstLine=File.ReadLines(path).First();
            File.WriteAllLines(legacy,new[]{string.Join("\t",firstLine.Split('\t').Skip(7)),firstLine.Replace("\t850\t","\t840\t")});
            var old=new DrawLog(legacy);
            Ok(old.Batches.Count==1 && old.Batches[0].Odds==null && old.Skipped==1,"legacy rows do not inherit a rate and corrupt weights are skipped");
            string csv=Path.Combine(dir,"history.csv");
            DrawLog.Export(csv,read.Batches,x=>true);
            Ok(File.ReadAllLines(csv).Length==15 && File.ReadAllText(csv).Split(new[]{"\"2000\""},StringSplitOptions.None).Length==2
                && File.ReadAllBytes(csv).Take(3).SequenceEqual(new byte[]{239,187,191}),"one fee per batch and UTF-8 BOM");
            var lines=File.ReadAllLines(csv);
            Ok(lines[0].Contains("抽卡机等级") && lines.Skip(1).All(x=>x.Contains("85.0%") && x.Contains("14.5%") && x.Contains("0.5%"))
                && lines[13].Contains("S 100%") && lines[14].Contains("U 100%"),"CSV machine and separate guarantees");
            Reject(()=>DrawLog.Export(csv,read.Batches,x=>true),"preserve existing files");
            read.Clear();Ok(!File.Exists(path) && File.Exists(csv) && read.Batches.Count==0,"clear log only");
            Console.WriteLine("Draw history, receipt validation, duplicate results, tickets and CSV checks passed.");
        }
    }
}
