using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using static V3Studio.GameData;

namespace V3Studio
{
    internal static partial class Verifier
    {
        private static void ExtendedChecks(string dir)
        {
            CheckSavedHand(dir);
            var sample=Fixture();
            var start=sample.Copy();
            int hero=sample.Graduates().First();
            var group=start.Party().Select(start.Master).ToArray();
            var team=new EditSession(start);
            var swapped=group.Reverse().ToArray();
            team.Apply("party",g=>g.SetParty(swapped));
            Ok(team.Current.Party().Select(team.Current.Master).SequenceEqual(swapped),"party swap");
            Ok(team.Current.Party().All(p=>team.Current.SameCharacterData(p,team.Current.Master(p))),"party data");
            Ok(Changes.Report(start,team.Current).Count(x=>x.Group=="迷宫编队")==4,"swap preview");
            Reject(()=>team.Apply("dupe",g=>g.SetParty(Enumerable.Repeat(hero,4).ToArray())),"duplicate hero");
            Reject(()=>team.Apply("partial",g=>g.SetParty(group.Take(2).ToArray())),"party size");
            Reject(()=>team.Apply("invalid",g=>g.SetParty(group.Select(v=>v+1).ToArray())),"bad record");
            team.Apply("following",g=>g.Boost(Team,999));
            Ok(team.Current.N(swapped[0]+4)==99 && team.Current.Total(Team,7)==999,"mirrored after swap");
            var bad=start.Copy();bad.Data[Team+68]^=1;
            Reject(()=>bad.SetParty(swapped),"no copy from stale team");
            var hand=start.Copy();Buffer.BlockCopy(BitConverter.GetBytes(3),0,hand.Data,Hand,4);
            hand.Data[Hand+40]=1;
            Ok(hand.ValidHand && hand.OccupiedHand().Count()==1,"hand format");
            var tmp=hand.Copy();tmp.ChangeHand(0,15);
            Ok(Changes.Fields(hand,tmp).Single().Offset==Hand,"replace hand");
            Ok(Changes.Report(hand,tmp).Count==1,"report hand");
            Reject(()=>tmp.ChangeHand(1,8),"empty slot");
            Reject(()=>tmp.ChangeHand(0,16),"unknown card");
            var broken=tmp.Copy();broken.Data[Hand+40]=3;
            Reject(()=>broken.ChangeHand(0,8),"unknown hand layout");
            for(int id=1001;id<=1200;id++)
            {
                var obj=Catalog.Items[id];
                if(!obj.Craftable)continue;
                var z=sample.Copy();
                z.SetGold(0);
                z.SupplyRecipe(id,4,true);
                Ok(obj.Ingredients().All(q=>z.StockForRecipe(q.Key)>=q.Value*4) && z.N(Gold)==obj.CraftPrice*4,"recipe "+id);
                var dupe=z.Copy();dupe.SupplyRecipe(id,4,true);
                Ok(Changes.Equal(z.Data,dupe.Data),"no excess grant "+id);
                Ok(Changes.Fields(sample,z).Count>0,"recipe whitelist "+id);
            }
            Ok(Catalog.Items.Values.Where(o=>o.Kind==6).All(o=>!string.IsNullOrWhiteSpace(o.Location)),"material locations");
            Ok(Catalog.SkillById[1].Price(0,0,10)==214,"cost from zero");
            var student=sample.Copy();student.SetSkills(Student,new[]{9});
            Ok(student.NextSkillCost(Student).SequenceEqual(new[]{80,0,0}),"skill cost");
            student.SetSkills(Student,new[]{10});Ok(student.NextSkillCost(Student).Sum()==0,"maxed");
            var kit=new EditSession(sample);
            Reject(()=>kit.Apply("missing",g=>g.EquipSet(hero,0,false)),"free gear required");
            Ok(!kit.Dirty,"no partial equip");
            for(int j=0;j<4;j++)
            {
                int ix=j;
                kit.Apply("dress",g=>g.EquipSet(hero,ix,true));
                var d=kit.Current;
                Ok(Enumerable.Range(0,5).All(k=>d.N(hero+20+k*8)==GearSet(ix)[k]),"gear set "+ix);
                Ok(Enumerable.Range(1,5).All(k=>d.Entries(k).Count(e=>e.Used && e.Owner==((d.N(hero)<<16)|d.N(hero+12)))==1),"inventory owners "+ix);
                Ok(d.SameCharacterData(hero,d.Partner(hero)),"mirror gear "+ix);
                Ok(!kit.Apply("repeat",g=>g.EquipSet(hero,ix,false)),"equipping twice is idempotent");
            }
            kit.Apply("two",g=>g.EquipSet(group[1],3,true));
            Ok(kit.Current.CountItem(1080)==2,"no stealing from first member");
            var inv=sample.Copy();inv.CompleteSet(Catalog.Items.Keys.Where(x=>x<2000).ToArray(),1);
            Ok(Enumerable.Range(1001,200).All(id=>inv.CountItem(id)>0),"all gear");
            inv.FillMaterials(true,99); var round=Load(inv.Data);
            Ok(round.Entries(6).Count()==200,"full bag");
            var full=sample.Copy();
            while(full.Entries(1).Count()<300)full.AddEquipment(1001,Math.Min(4,300-full.Entries(1).Count()));
            var safe=new EditSession(full);Reject(()=>safe.Apply("overflow",g=>g.AddEquipment(1001,1)),"inventory capacity");Ok(!safe.Dirty,"overflow atomic");
            var multi=new EditSession(sample);multi.Apply("catalog",g=>{
                foreach(var c in Catalog.Cards)
                {
                    g.Unlock(c,7);
                    for(int slot=0;slot<3;slot++)
                    {
                        int p=Address(c.Index,slot);
                        if(g.N(p)==0)g.AddGraduate(c,slot,slot,c.Index%5);
                    }
                }
            });
            var data=multi.Current;
            Ok(data.Graduates().Count()==159 && data.CardCount==159,"complete roster");
            var testfirst=data.Copy();var types=new HashSet<int>();
            foreach(var person in Catalog.Cards)
            {
                if(!types.Add(person.Growth))continue;
                int p=Address(person.Index,0);
                for(int level=1;level<=99;level++)
                {
                    testfirst.SetLevel(p,level);
                    for(int j=0;j<8;j++)
                    {
                        int goal=((j*99+level)%3==0)?999:(j%2==0?1:(level+j));
                        testfirst.SetTotal(p,j,goal);
                        if(testfirst.Total(p,j)!=goal)throw new Exception("rounding "+person.Name+" lv."+level+" j"+j+" => "+testfirst.Total(p,j)+" expected "+goal);
                    }
                }
            }
            Ok(types.Count==9,"all growth profiles, 99 levels, 8 attributes");
            testfirst.Validate();
            Ok(Changes.Fields(data,testfirst).Count>0,"all stats whitelist");
            Ok(Load(testfirst.Data).Graduates().Count()==159,"roundtrip max roster");
            var random=new Random(4601);var history=new EditSession(sample);
            for(int trial=0;trial<80;trial++)
            {
                var original=history.Current;int j=random.Next(8),n=random.Next(1,1000),p=group[random.Next(group.Length)];
                history.Apply("random",g=>{g.SetLevel(p,random.Next(1,100));g.SetTotal(p,j,n);g.SetGold(random.Next(10000));});
                Ok(history.Current.Total(p,j)==n,"random total");
                byte[] actual=(byte[])original.Data.Clone();
                foreach(var f in Changes.Fields(original,history.Current))Buffer.BlockCopy(f.Value,0,actual,f.Offset,f.Length);
                Ok(Changes.Equal(actual,history.Current.Data),"lossless field set");
                var after=history.Current;
                history.Undo();Ok(history.Current==original,"undo roundtrip");
                history.Redo();Ok(history.Current==after,"redo roundtrip");
            }
            int steps=0;
            while(history.CanUndo){history.Undo();steps++;}
            Ok(steps==60,"history bound");
            string target=Path.Combine(dir,"recovery.dat");
            File.WriteAllBytes(target,sample.Data);
            string good=SaveFiles.MakeBackup(target,sample.Data,"manual");
            if(!SaveFiles.Running())
            {
                File.WriteAllBytes(target,new byte[]{1,2,3});
                string corrupt=SaveFiles.Restore(target,SaveFiles.ReadCurrentForRecovery(target),good);
                Ok(File.ReadAllBytes(corrupt).SequenceEqual(new byte[]{1,2,3}),"preserve damaged input");
                Ok(Changes.Equal(sample.Data,SaveFiles.Open(target).Data),"restore damaged file");
            }
            Reject(()=>SaveFiles.Export(Path.Combine(dir,"567640","remote","b.dat"),sample),"cloud export");
            Reject(()=>SaveFiles.Export(Path.Combine(dir,"bad.ext"),sample),"file type");
            Reject(()=>SaveFiles.Export(Path.Combine(dir,"live.dat"),new GameData(sample.Data,true)),"raw mode snapshot");
            Console.WriteLine("Extended checks passed: recipes, party, recovery and 9 growth profiles.");
        }
    }
}