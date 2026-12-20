using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Diagnostics;

using static V3Studio.GameData;

namespace V3Studio
{
    internal static partial class Verifier
    {
        static int checks;
        static void Ok(bool a,string reason)
        {
            if(!a) throw new InvalidOperationException(reason);
            checks++;
        }
        static void Reject(Action f,string problem)
        {
            try { f(); } catch (InvalidDataException) { checks++;return; } catch (IOException) {checks++;return;}
            throw new Exception("Accepted: "+problem);
        }
        private static void CheckLocales()
        {
            Ok(Locale.TextCount>=1000 && Locale.NameCount==667,"bundled UI and name translations");
            for(int lang=0;lang<4;lang++)
            {
                Locale.Select(lang,false);
                Ok(Locale.T("抽卡机等级")==new[]{"抽卡机等级","抽卡機等級","Machine level","マシンレベル"}[lang] &&
                    Locale.T("12345")=="12345" && StoryCatalog.Presents.Values.All(x=>!string.IsNullOrEmpty(x.Name))
                    && Catalog.People.Keys.All(x=>!string.IsNullOrEmpty(Catalog.Name(x))),"localized terms "+lang);
                if(lang==2)Ok(Changes.Month(0)=="Year 1 · April" && Changes.Month(35)=="Year 3 · March","English school calendar");
            }
            Locale.Select(0,false);
        }
        public static int Main(string[] args)
        {
            Console.OutputEncoding=new UTF8Encoding(false);
            try
            {
                if(args.Length==1 && args[0]=="--fixture-child")return Child();
                if(args.Length==1 && args[0]=="--read-clock")
                {
                    using(var clock=GameLink.GameClock.Open())
                    {
                        long a=clock.Counter();var watch=Stopwatch.StartNew();int ready=0;
                        for(int j=0;j<30;j++){Thread.Sleep(50);if(clock.CanMeasure())ready++;}
                        double fps=(clock.Counter()-a)/watch.Elapsed.TotalSeconds;
                        Console.WriteLine("Read-only frame sampling: {0:0.00} logic frames/s. Timer snapshots: {1}/30. Edits: {2}",fps,ready,clock.Updates);
                        Ok(ready>0 && fps>0 && clock.Updates==0 && !clock.IsRunning,"read-only timer identification");
                    }
                    return 0;
                }
                if(args.Length>0 && args[0]=="--read-story")
                {
                    var g=GameLink.Connect().ReadMainOnly();
                    Console.WriteLine("Read-only main | level {0} EXP {1} FP {2} badges {3} casino {4} | inventory {5} | relationships {6}",
                        g.H(StoryLevel),g.N(Experience),g.H(FriendPoints),g.H(Mono),g.N(Casino),
                        StoryCatalog.Presents.Values.Count(x=>g.Quantity(x.Id)>0),
                        Enumerable.Range(1,15).Count(i=>g.Affection(i)>=0 && g.Affection(i)<=100));
                    return 0;
                }
                if(args.Length>0 && args[0]=="--read-live")
                {
                    var link=GameLink.Connect();
                    var a=link.Snapshot();
                    if(a.HasStory && !a.Ready)
                    {
                        Console.WriteLine("Read-only live story and Salmon | level {0} XP {1} Monocoins {2} Casino {3}",
                            a.H(StoryLevel),a.N(Experience),a.H(Mono),a.N(Casino));
                        if(args.Length>1)
                        {
                            var slot=SaveFiles.Open(args[1]);
                            Ok(slot.HasStory && Changes.StoryRegions.All(r=>Enumerable.Range(r.Item1,r.Item2)
                                .All(offset=>a.Data[offset]==slot.Data[offset])),"main mode differs from slot");
                            Console.WriteLine("All editable main and Salmon regions match the slot.");
                        }
                        return 0;
                    }
                    Console.WriteLine("Readonly live session  "+link.ProcessId+"   G "+a.N(GameData.Gold)+"   Floor "+a.N(GameData.FloorRecord)+"  Cards "+a.CardCount+"  Materials "+a.Entries(6).Count());
                    Console.WriteLine(a.HasBoard
                        ? "当前棋盘  "+a.Label(GameData.Student)+"  等级 "+a.N(GameData.Student+4)+"  "+Catalog.Ranks[a.N(GameData.Student+8)]+"  "+Changes.Month(a.BoardTurn)
                            +"  属性 "+string.Join("/",Enumerable.Range(0,8).Select(j=>a.Effective(GameData.Student,j)))+"  碎片 "+string.Join("/",Enumerable.Range(0,3).Select(j=>a.N(GameData.Shards+4*j)))
                            +"  技能 "+string.Join("/",a.Skills(GameData.Student))+"  可用手牌 "+a.OccupiedHand().Count()
                        : "未检测到当前棋盘，已隔离存档快照。");
                    if(a.HasBoard)
                    {
                        if(!a.ValidHand)Console.WriteLine(a.ResolvingDraw?"等待游戏完成选牌":"手牌数据尚未就绪");
                        else Console.WriteLine("手牌 "+string.Join("、",a.OccupiedHand().Select(i=>
                            Catalog.BoardCards[a.HandId(i)]+(a.EffectMismatch(i)?"（实际效果为"+Catalog.BoardCards[a.HandEffect(i)]+"）":" ✓"))));
                    }
                    if(a.InGacha)Console.WriteLine("抽卡 "+(a.Gacha.Rpg?"迷宫":"培育计划")+" / "+(a.Gacha.Ready?"可编辑":"结算或切换中")+
                        " / 可用 "+a.N(GameData.Gold)+" / 钱包 "+a.N(GameData.LiveWallet)+" / 显示 "+a.N(GameData.LiveDisplay));
                    var odds=a.Gacha?.Odds;
                    if(odds!=null)Console.WriteLine("Machine {0} | N {1} S {2} U {3} | Single {4} G / 10x {5} G",odds.Label,
                        DrawOdds.Percent(odds.N),DrawOdds.Percent(odds.S),DrawOdds.Percent(odds.U),odds.Single,odds.Ten);
                    Console.WriteLine("Live RPG: "+a.InDungeon);
                    foreach(int t in a.Party())Console.WriteLine("{0} {1} | {2}/{3} {4}/{5} | {6} | {7} | {8}",a.Label(t),a.N(t+4),a.N(t+56),a.Effective(t,0),a.N(t+68),a.Effective(t,1),
                        string.Join("/",Enumerable.Range(2,6).Select(j=>a.Effective(t,j))),string.Join("，",a.Skills(t).Select(Catalog.SkillName)),
                        string.Join("，",Enumerable.Range(0,5).Select(j=>Catalog.ItemName(a.N(t+20+8*j)))));
                    if(args.Length>1)
                    {
                        var file=SaveFiles.Open(args[1]);
                        int changes=Enumerable.Range(GameLink.Origin,GameLink.Length).Count(i=>(i<GameData.BoardFlag||i>=GameData.BoardFlag+0x1000)&&a.Data[i]!=file.Data[i]);
                        Console.WriteLine("Differences to file in shared mode data (excluding board): "+changes);
                        Ok(changes==0,"Game mode block differs");
                    }
                    Console.WriteLine("Read-only check passed.");
                    return 0;
                }
                string dir=Path.GetFullPath("work/test-"+Guid.NewGuid().ToString("N").Substring(0,8));
                Directory.CreateDirectory(dir);
                SaveFiles.BackupHome=Path.Combine(dir,"backups");
                Ok(Catalog.People.Count==54 && Catalog.Cards.Count==53 && Catalog.Skills.Count==50,"catalog");
                Ok(Catalog.Items.Count==400,"inventory");
                foreach(var v in Catalog.BuildIds)Ok(v.All(x=>Catalog.SkillById.ContainsKey(x)),"build");
                TestSlot(Fixture(),dir);
                MemoryTest();
                VerifyCalendar();
                ExtendedChecks(dir);
                CheckLocales();
                CheckStory(dir);
                CheckHistory(dir);
                foreach(string p in args)
                {
                    string[] files=Directory.Exists(p)?Directory.GetFiles(p,"*.dat"):new[]{p};
                    foreach(var fn in files)
                    {
                        byte[] before=File.ReadAllBytes(fn);
                        var src=GameData.Load(before);
                        Ok(Changes.Equal(src.Copy().Data,before),"roundtrip");
                        if(src.HasStory)CheckStoryCopy(src,dir);
                        if(!src.Ready){Reject(()=>new EditSession(src).Apply("wrong",x=>x.SetGold(1)),"empty");continue;}
                        TestSlot(src,dir);
                        Ok(Changes.Equal(File.ReadAllBytes(fn),before),"input unchanged");
                        Console.WriteLine("{0} G {1} | graduates {2} | party {3} | mats {4} | cards {5}",fn,src.N(GameData.Gold),src.Graduates().Count(),src.Party().Count(),src.Entries(6).Count(),src.CardCount);
                    }
                    Console.WriteLine("Read and roundtripped "+files.Length+" save(s).");
                }
                Console.WriteLine("PASS  "+checks+" checks");
                return 0;
            }
            catch(Exception e){Console.WriteLine("FAIL: "+e);return 1;}
        }
        static void TestSlot(GameData a,string dir)
        {
            var before=(byte[])a.Data.Clone();
            Reject(()=>GameData.Load(new byte[50]),"truncation");
            Reject(()=>GameData.Load(new byte[GameData.FileSize]),"non save");
            var x=a.Copy(); x.Data[GameData.Bag]^=1; Reject(()=>GameData.Load(x.Data),"bad capacity");
            var session=new EditSession(a);
            Reject(()=>session.Apply("invalid",d=>d.SetGold(-1)),"negative");
            Reject(()=>session.Apply("outside",d=>d.Data[0x580]^=1),"whitelist");
            Reject(()=>session.Apply("batch",d=>{d.SetGold(10);d.SetLevel(d.Graduates().First(),104);}),"invalid level");
            Ok(!session.Dirty,"atomic error");
            foreach(int p in a.Graduates())
            {
                for(int j=0;j<8;j++)
                    Ok(Math.Abs(a.Base(p,j)-Catalog.Growth(a.N(p),j,a.N(p+4)))<0.0001,"base "+a.Label(p)+" "+j);
                for(int j=0;j<2;j++)Ok(a.Effective(p,j)==a.N(p+56+12*j),"effective "+a.Label(p)+" "+j);
                Ok(a.Skills(p).All(id=>Catalog.SkillById.ContainsKey(id)),"skills");
                var d=a.Copy();
                d.SetLevel(p,99);d.SetTotal(p,2,623);d.SetTotal(p,0,945);d.SetRank(p,2);d.SetSkills(p,Catalog.BuildIds[1]);
                Ok(d.Total(p,2)==623 && d.N(p+4)==99 && d.Effective(p,0)==d.N(p+56),"stats");
                int t=d.Partner(p);
                if(t!=0)Ok(d.Skills(p).SequenceEqual(d.Skills(t)) && d.Total(t,2)==623 && d.N(t+4)==99, "mirror");
                Reject(()=>d.SetSkills(p,new[]{1,2}),"dup skills");
                Reject(()=>d.SetSkills(p,new[]{111}),"unsupported skill");
                Ok(Changes.Fields(a,d).Count>0,"has fields");
                GameData.Load(d.Data);
            }
            foreach(int t in a.Party()) Ok(a.Master(t)<GameData.Student,"matching slot");
            session.Apply("currency",d=>d.SetGold(123456));
            Ok(session.Dirty && session.Current.N(GameData.Gold)==123456,"gold");
            Ok(Changes.Fields(a,session.Current).Count==1,"one field");
            session.Undo();Ok(!session.Dirty && session.CanRedo,"undo");session.Redo();Ok(session.Dirty,"redo");
            session.Apply("all",d=>{
                foreach(var person in Catalog.Cards)d.Unlock(person,7);
                d.FillMaterials(true,99);
                d.CompleteSet(new[]{1020,1040,1120,1140,1160,1180},4);
                d.AddEquipment(1200,1);
                d.Equip(d.Graduates().First(),1,d.Entries(1).Last(e=>e.Id==1020 && !e.Used).Serial);
            });
            x=session.Current;
            Ok(x.Entries(6).Count()==200 && x.Entries(6).All(e=>e.Quantity==99),"materials");
            Ok(x.CardCount==159,"cards");
            Ok(x.AllEntries().Select(z=>z.Serial).Distinct().Count()==x.AllEntries().Count(),"serials");
            Ok(x.CountItem(1020)>=4,"equipment");
            int main=x.Graduates().First();
            Ok(x.N(main+20)==1020,"equip");
            session.Apply("remove",d=>d.Equip(main,1,-1));
            Ok(session.Current.N(main+16)==-1 && session.Current.N(main+20)==0,"unequip");
            var slot=Catalog.Cards.First(c=>a.N(GameData.Address(c.Index,0))==0);
            session.Apply("add",d=>d.AddGraduate(slot,0,2,1));
            Ok(session.Current.Graduates().Count()==a.Graduates().Count()+1,"graduate");
            Reject(()=>session.Apply("overwrite",d=>d.AddGraduate(slot,0,1,0)),"overwrite");
            if(a.HasBoard)
            {
                session.Apply("shard",d=>{ d.SetShards(2,999);d.SetTurn(d.BoardTurn/12*12+3); });
                Ok(session.Current.N(GameData.Shards+8)==999,"fragment");
                Reject(()=>session.Apply("year",d=>d.SetTurn((d.BoardTurn+12)%36)),"cross year");
            }
            var rows=Changes.Report(a,session.Current);
            Ok(rows.Count>0,"report");Ok(Changes.Equal(before,a.Data),"source stable");
            var target=Path.Combine(dir,"SAVE-DATA"+Guid.NewGuid().ToString("N").Substring(0,8)+".dat");
            var outFile=target+".copy.dat";
            File.WriteAllBytes(target,before);
            SaveFiles.Export(outFile,session.Current); Reject(()=>SaveFiles.Export(outFile,session.Current),"clobber export");
            Ok(Changes.Equal(SaveFiles.Open(outFile).Data,session.Current.Data),"export");
            var bak=SaveFiles.MakeBackup(target,before,"manual");
            Ok(Changes.Equal(SaveFiles.ReadBackup(target,bak),before),"backup");
            Reject(()=>SaveFiles.ReadBackup(outFile,bak),"other path");
            if (!SaveFiles.Running())
            {
                var copy=a.Copy();copy.Data[0x208]^=1;
                File.WriteAllBytes(target,copy.Data);Reject(()=>SaveFiles.Write(target,a,session.Current),"stale");
                File.WriteAllBytes(target,before);
                string auto=SaveFiles.Write(target,a,session.Current);
                Ok(Changes.Equal(File.ReadAllBytes(target),session.Current.Data),"replace");
                string recover=SaveFiles.Restore(target,session.Current.Data,auto);
                Ok(Changes.Equal(File.ReadAllBytes(target),before),"restore");
                Ok(Changes.Equal(SaveFiles.ReadBackup(target,recover),session.Current.Data),"backup restore");
                Ok(SaveFiles.ListBackups(target).Count()==3,"backup list");
            }
            else Reject(()=>SaveFiles.Write(target,a,session.Current),"game running");
            File.WriteAllBytes(bak,session.Current.Data);
            Reject(()=>SaveFiles.ReadBackup(target,bak),"tamper");
        }
    }
}