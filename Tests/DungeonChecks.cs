using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using static V3Studio.GameData;
using static V3Studio.GameLink;

namespace V3Studio
{
    internal static partial class Verifier
    {
        // Independent synthetic process. The checkpoint, graduate and current party
        // deliberately disagree. No production game handle is used by these tests.
        private sealed partial class DungeonFixture : IDisposable
        {
            private readonly long start,slot,root,image,host,task,party,units,bank,wallet,serial,store,actors,other;
            private byte[] shadow;
            private long savedBoard;
            private static void W(long a,long v)=>Marshal.WriteInt64((IntPtr)a,v);
            private static void I(long a,int v)=>Marshal.WriteInt32((IntPtr)a,v);
            private static long P(long a)=>Marshal.ReadInt64((IntPtr)a);
            private static void Copy(long a,byte[] b,int index,int count)=>Marshal.Copy(b,index,(IntPtr)a,count);
            private static byte[] Bytes(long p,int count)
            {
                var b=new byte[count];Marshal.Copy((IntPtr)p,b,0,count);return b;
            }
            private void Hero(long hero,byte[] b,int at)
            {
                W(hero,image+HeroTable);W(hero+OwnerAt,store);
                Copy(hero+KeyAt,b,at,16);Copy(hero+GearAt,b,at+16,40);
                Copy(hero+StatsAt,b,at+56,92);
            }
            private static GameData ExampleRpg()
            {
                var g=Fixture();
                byte[] b=g.Data;
                void Put(int pos,int val)=>Buffer.BlockCopy(BitConverter.GetBytes(val),0,b,pos,4);
                Array.Clear(b,Team,TeamEnd-Team);
                Array.Clear(b,Roster,162*Stride);
                for(int j=0;j<162;j++)Put(Roster+j*Stride+4,1);
                Array.Clear(b,NextItem,BagEnd-NextItem);
                for(int k=0;k<7;k++)
                {
                    int pocket=Bag+k*BagSize;Put(pocket,300);
                    for(int i=0;i<300;i++)Put(pocket+12+i*20,-1);
                }
                g.SetGold(887901);Put(FloorRecord,13);
                g.SetMaterial(2005,22);g.SetMaterial(2001,15);g.SetMaterial(2003,20);
                int[] students={111,129,16,110,1};
                for(int i=0;i<students.Length;i++)
                {
                    var who=Catalog.People[students[i]];
                    g.AddGraduate(who,0,i<2?1:0,0);
                    int at=Address(who.Index,0);
                    g.SetLevel(at,new[]{81,99,35,30,37}[i]);
                    if(i==1)
                    {
                        int[] values={223,210,193,175,102,188,257,174};
                        for(int j=0;j<8;j++)g.SetTotal(at,j,values[j]);
                        g.SetSkills(at,new[]{20,50,80,480,490});
                        foreach(int id in new[]{1043,1102,1121,1163})
                        {
                            int kind=Catalog.Items[id].Kind;
                            g.AddEquipment(id,1);
                            g.Equip(at,kind,g.Entries(kind).Single().Serial);
                        }
                    }
                    if(i<4)Buffer.BlockCopy(b,at,b,Team+i*Stride,Stride);
                }
                Put(Team+Stride+56,223);Put(Team+Stride+68,210);Put(Team+Stride*3+56,23);
                g.Validate();return g;
            }
            internal DungeonFixture(long origin,long anchor)
            {
                image=Process.GetCurrentProcess().MainModule.BaseAddress.ToInt64();
                start=origin;slot=anchor;
                root=Marshal.AllocHGlobal(0xAC000).ToInt64();
                Copy(root,new byte[0xAC000],0,0xAC000);
                host=root;task=root+0x80;party=root+0x180;units=root+0x208;
                wallet=root+0x800;serial=root+0x840;store=root+0x900;
                bank=root+0x1000;actors=root+0x5B000;other=root+0x74000;
                W(slot+64,0);W(host,image+HostTable);W(host+8,task);
                W(task,image+RpgTaskTable);Copy(task+8,Encoding.ASCII.GetBytes("RpgMainTask\0"),0,12);
                W(task+0x28,host+0x38);W(party,units);W(units-8,4);W(party+40,store);
                var g=ExampleRpg();
                Copy(wallet,g.Data,Origin,24);I(serial,g.N(NextItem));
                for(int i=0;i<162;i++)Hero(bank+i*HeroSize,g.Data,Roster+i*Stride);
                for(int i=0;i<4;i++)
                {
                    long a=actors+HeroSize*i;
                    Hero(a,g.Data,Team+Stride*i);
                    W(units+UnitSize*i,image+UnitTable);W(units+UnitSize*i+8,a);
                }
                W(store,image+InventoryTable);
                for(int k=0;k<7;k++)
                {
                    long pocket=store+8+k*PocketSize,vector=root+0x60000+0x1000*k;
                    int count=g.Entries(k).Count();
                    W(pocket,image+PocketTable);W(pocket+8,vector);W(pocket+16,vector+count*8);W(pocket+24,vector+300*8);
                    I(pocket+32,300);I(pocket+36,count);
                    int j=0;
                    foreach(var row in g.Entries(k))
                    {
                        long item=root+0x68000+k*0x1000+j*0x80;
                        W(vector+8*j++,item);W(item,image+(k==6?MaterialTable:GearTable));I(item+8,row.Id);
                        I(item+12,k);I(item+16,row.Serial);I(item+(k==6?24:92),row.Quantity);
                        if(k!=6)I(item+96,row.Owner);
                    }
                }
            }
            internal bool Control(string command)
            {
                if(command.StartsWith("draw-") || command.StartsWith("story-"))return ExtraCommand(command);
                if(command=="rpg")
                {
                    savedBoard=P(slot+8);W(slot+8,0);
                    W(slot+64,host);W(slot+72,party);W(slot+80,bank);W(slot+88,wallet);W(slot+96,serial);
                    // The saved party still has the previous character in slot 2.
                    I(start+Team-Origin+Stride,1);I(start+Team-Origin+Stride+4,37);
                    shadow=Bytes(start,Length);
                }
                if(command=="rpg-shadow")return Changes.Equal(shadow,Bytes(start,Length));
                if(command=="rpg-exit"){W(slot+64,0);W(slot+8,savedBoard);}
                if(command=="hurt")I(actors+HeroSize+StatsAt,131);
                if(command=="rest")I(actors+HeroSize+StatsAt,223);
                if(command=="swap-party")
                {
                    long a=P(units+8),b=P(units+UnitSize+8);
                    W(units+8,b);W(units+UnitSize+8,a);
                }
                if(command=="bad-hero")W(actors+HeroSize,0);
                if(command=="bad-link")W(actors+HeroSize+OwnerAt,0);
                if(command=="bad-party")W(units+UnitSize,0);
                if(command=="bad-task")W(task,0);
                if(command=="bad-mat")W(root+0x6e000,0);
                if(command=="wrong-size")W(units-8,5);
                if(command=="empty-member")W(units+3*UnitSize+8,0);
                if(command=="duplicate")W(units+3*UnitSize+8,actors);
                if(command=="no-manager")W(slot+72,0);
                if(command=="rpg-repair")
                {
                    W(slot+72,party);W(actors+HeroSize,image+HeroTable);W(actors+HeroSize+OwnerAt,store);
                    W(units+UnitSize,image+UnitTable);W(task,image+RpgTaskTable);
                    W(root+0x6e000,image+MaterialTable);W(units-8,4);
                    W(units+3*UnitSize+8,actors+3*HeroSize);
                }
                if(command=="relocate" || command=="relocate-identical")
                {
                    Copy(other,Bytes(start,Length),0,Length);
                    if(command=="relocate")I(other+Gold-Origin,135000);
                    for(int j=0;j<3;j++)
                    {
                        long a=other+Length+64+j*8;
                        W(other+Length+j*8,a);W(a,other+(j==0?0:j==1?0x20000:0x21000));
                    }
                    W(slot,other);
                }
                if(command=="return")W(slot,start);
                if(command=="same-base-new-manager")
                {
                    W(root+0x98000,start+0x20000);W(start+Length+8,root+0x98000);
                }
                if(command=="old-manager")W(start+Length+8,slot+32);
                return true;
            }
            public void Dispose()=>Marshal.FreeHGlobal((IntPtr)root);
        }
        private static void VerifyDungeon(GameLink link,Action<string> send)
        {
            send("rpg");
            var a=link.Snapshot();
            int at=Team+Stride,m=a.Master(at);
            Ok(a.InDungeon && !a.HasBoard && a.Party().Select(p=>a.N(p)).SequenceEqual(new[]{111,129,16,110}),"deployed lineup");
            Ok(m!=at && a.N(m)==129 && a.N(at+4)==99 && a.N(at+8)==1,"second slot");
            Ok(a.N(at+56)==223 && a.N(at+68)==210 && a.N(m+56)==245 && a.N(m+68)==294,"deployed vs graduate current HP/SP");
            Ok(Enumerable.Range(0,8).Select(j=>a.Effective(at,j)).SequenceEqual(new[]{245,294,193,175,102,225,257,226}),"screenshot stats with items");
            Ok(a.Skills(at).SequenceEqual(new[]{20,50,80,480,490}),"deployed skills");
            Ok(Enumerable.Range(0,5).Select(j=>a.N(at+20+8*j)).SequenceEqual(new[]{1043,1102,1121,0,1163}),"deployed gear");
            Ok(a.N(Gold)==887901 && a.N(FloorRecord)==13 && a.CountItem(2005)==22 && a.Entries(6).Count()==3,"live money and bag");
            Ok(a.AllEntries().Count(x=>x.Used)==4 && a.N(NextItem)==7,"equipment ownership");
            var edit=a.Copy();edit.Heal(at);edit.SetRank(at,2);edit.SetTotal(at,2,202);edit.SetSkills(at,Catalog.BuildIds[1]);edit.SetGold(676123);edit.SetMaterial(2005,64);
            Ok(edit.N(at+8)==2 && edit.N(m+8)==1 && edit.CardCount==a.CardCount,"deployed rank does not unlock cards or affect graduate");
            Ok(edit.N(at+56)==245 && edit.N(at+68)==294 && edit.Effective(m,2)==193,"party heal and independent details");
            Ok(Changes.Fields(a,edit).All(x=>x.Offset==Gold || (x.Offset>=MaterialBag && x.Offset<BagEnd) || (x.Offset>=Team && x.Offset<TeamEnd)),"no hidden graduate edits");
            Ok(Changes.Report(a,edit).Any(z=>z.Group.Contains("终里赤音") && z.Group.Contains("队员")),"preview identifies deployed character");
            int count=Changes.Fields(a,edit).Count;
            foreach(int number in new[]{1,2,4,count})
            {
                link.SimulatedFailureAfter=number;
                Reject(()=>link.Apply(a,edit),"partial RPG failure");
                Ok(Equivalent(a,link.ReadCurrent()),"partial RPG rollback");
                send("rpg-shadow");
            }
            link.SimulatedFailureAfter=-1;
            var applied=link.Apply(a,edit);
            Ok(Equivalent(applied,edit) && applied.N(Gold)==676123 && applied.CountItem(2005)==64,"RPG live edits");
            Ok(applied.N(at+56)==245 && applied.Effective(at,2)==202 && applied.Effective(m,2)==193,"correct member changed");
            send("rpg-shadow");Ok(Equivalent(link.Revert(),a),"RPG rollback");send("rpg-shadow");
            var graduate=a.Copy();graduate.SetTotal(m,3,403);graduate.SetLevel(m,96);
            Ok(graduate.N(at+4)==99,"graduate does not change current deployment");
            Ok(Equivalent(link.Apply(a,graduate),graduate),"graduate mapping");link.Revert();send("rpg-shadow");
            foreach(var scenario in new[]{"bad-hero","bad-party","bad-link","bad-task","no-manager","wrong-size","bad-mat","duplicate"})
            {
                send(scenario);
                Reject(()=>link.Snapshot(),"invalid dungeon "+scenario);
                Reject(()=>link.ReadLatest(),"no fallback "+scenario);
                Reject(()=>link.Apply(a,edit),"no write "+scenario);
                send("rpg-repair");Ok(Equivalent(a,link.ReadLatest().Data),"repaired "+scenario);
            }
            send("empty-member");var sparse=link.Snapshot();
            Ok(sparse.Party().Count()==3 && sparse.N(Team+3*Stride)==0,"no fourth member instead of fallback");
            send("rpg-repair");
            send("hurt");Ok(link.ReadLatest().Data.N(at+56)==131,"damage reflected");
            Reject(()=>link.Apply(a,edit),"no stale HP");send("rest");
            send("swap-party");Ok(link.ReadLatest().Data.N(Team)==129 && link.ReadLatest().Data.N(at)==111,"live swap");
            Reject(()=>link.Apply(a,edit),"no old party edit");send("swap-party");send("rpg-shadow");
            send("rpg-exit");var plain=link.Snapshot();
            Ok(!plain.InDungeon && !plain.Party().Any(),"no stale party in another mode");
            Reject(()=>link.Apply(a,edit),"no stale after exit");
            var draft=plain.Copy();draft.SetGold(345678);var saved=link.Apply(plain,draft);
            send("relocate-identical");
            Reject(()=>link.ReadCurrent(),"pinned previous session");
            Reject(()=>link.Revert(),"old undo target");
            var next=link.ReadLatest();
            Ok(next.Link!=link && !next.Link.CanRevert && Changes.Equal(saved.Data,next.Data.Data) && !Equivalent(saved,next.Data),"new object same bytes resets session");
            Reject(()=>next.Link.Apply(saved,plain),"new link rejects previous draft");
            Reject(()=>Changes.Fields(next.Data,saved),"do not mix origins");
            send("return");link.Revert();send("relocate");
            next=link.ReadLatest();Ok(next.Data.N(Gold)==135000 && next.Link!=link,"F5 relocates");
            var after=next.Data.Copy();after.SetGold(300000);
            Ok(next.Link.Apply(next.Data,after).N(Gold)==300000,"safe edit after valid relocation");
            send("return");Ok(link.ReadCurrent().N(Gold)==plain.N(Gold),"old allocation untouched");
            send("same-base-new-manager");Reject(()=>link.ReadCurrent(),"changed manager");next=link.ReadLatest();
            Ok(next.Link!=link && !Equivalent(next.Data,plain),"manager replaced in place");send("old-manager");
            send("detach");Reject(()=>link.ReadLatest(),"between scenes");send("return");
            Ok(link.ReadLatest(true).Link!=link && link.ReadLatest().Link==link,"fresh identity after gap");
            Console.WriteLine("RPG checks passed: active party, graduate, gear, G, items, stale drafts, relocation and rollback.");
        }
    }
}
