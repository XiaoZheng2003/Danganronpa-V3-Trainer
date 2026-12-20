using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Linq;
using System.Text;
using static V3Studio.GameData;

namespace V3Studio
{
    internal static partial class Verifier
    {
        private sealed class BoardFixture
        {
            private readonly long origin,slot,host,task,student,deck,image;
            private byte[] original;
            private static void Put(long p,int value)=>Marshal.WriteInt32(new IntPtr(p),value);
            private static void Put64(long p,long value)=>Marshal.WriteInt64(new IntPtr(p),value);
            private static void Copy(byte[] b,int start,long p,int n)=>Marshal.Copy(b,start,new IntPtr(p),n);
            private byte[] Shadow()
            {
                var found=new byte[0x1000];
                Marshal.Copy(new IntPtr(origin+0x20000),found,0,found.Length);return found;
            }
            internal BoardFixture(long start,byte[] data)
            {
                image=Process.GetCurrentProcess().MainModule.BaseAddress.ToInt64();
                origin=start;slot=start+GameLink.Length+32;
                host=slot+0x100; task=slot+0x200; student=slot+0x400;deck=slot+0x6000;
                Put64(slot+8,host);Put64(host,image+GameLink.HostTable);Put64(host+8,task);
                Put64(task,image+GameLink.BoardTable);Put64(task+0xB8,0);
                Copy(Encoding.ASCII.GetBytes("SuccessMainTask\0"),0,task+8,16);
                Put64(task+0x28,host+0x38);Put64(task+0x90,student);Put64(task+0xA0,deck);
                Put64(student+0x1308,image+GameLink.StudentTable);
                Copy(data,YearIndex,task+0x34,8);
                Copy(data,Student,student+0x1B70,16);
                Copy(data,Student+16,student+0x1BA4,40);
                Copy(data,Student+56,student+0x1B10,92);
                Copy(data,BoardPosition,student+0x1D88,8);
                for(int j=0;j<3;j++)
                {
                    Put(student+0x1BD8+8*j,j);
                    Copy(data,Shards+4*j,student+0x1BDC+8*j,4);
                }
                InitCards();
                // The shadow intentionally disagrees with the running game.
                Put(origin+0x20000,0);
                Put(origin+0x20040,16);Put(origin+0x20044,1);Put(origin+0x20048,0);
                original=Shadow();
            }
            private long Cell(int index)=>deck+0x4300+32*index;
            private long Definition(int id)=>deck+80+1044*id;
            private void SetCard(int index,int id,int state)
            {
                long cell=Cell(index);
                Put64(deck+8*index,cell);Put(cell,id);Put(cell+4,state);
                Put64(cell+8,id<0?0:Definition(id));
                Put64(cell+16,0x12345678);
            }
            private void InitCards()
            {
                int[] effects={1,1,1,1,1,1,1,2,65536,4,5,6,7,8,131072,3};
                int[] steps={0,1,2,3,4,5,6,196607,65535,65535,65535,65535,65535,65535,65535,196607};
                for(int i=0;i<effects.Length;i++)
                {
                    Put(Definition(i)+1036,effects[i]);
                    Put(Definition(i)+1040,steps[i]);
                }
                for(int i=0;i<10;i++)SetCard(i,-1,0);
                Put(deck+0x4190,1);
            }
            // Behave like a card consumer: get the action and argument from the
            // selected definition, without interpreting the face ID as the effect.
            private bool CanPlay(int slotIndex,int action,int parameter)
            {
                long selected=Marshal.ReadInt64((IntPtr)(deck+8*slotIndex));
                if(selected!=Cell(slotIndex) || Marshal.ReadInt32((IntPtr)(selected+4))!=1)return false;
                long definition=Marshal.ReadInt64((IntPtr)(selected+8));
                if(definition<Definition(0) || definition>Definition(15))return false;
                return Marshal.ReadInt32((IntPtr)(definition+1036))==action &&
                       Marshal.ReadInt32((IntPtr)(definition+1040))==parameter;
            }
            private bool CheckCards()
            {
                int held=0;
                for(int i=0;i<10;i++)
                {
                    long cell=Cell(i);
                    int id=Marshal.ReadInt32((IntPtr)cell),state=Marshal.ReadInt32((IntPtr)(cell+4));
                    if(Marshal.ReadInt64((IntPtr)(deck+8*i))!=cell ||
                       Marshal.ReadInt64((IntPtr)(cell+16))!=0x12345678 ||
                       Marshal.ReadInt64((IntPtr)(cell+8))!=(id<0?0:Definition(id)))return false;
                    if(state==1)held++;
                    if(state==0?id!=-1:(id<0 || id>=16 || state>2 || state<0))return false;
                }
                return held<=5;
            }
            internal bool Control(string command)
            {
                switch(command)
                {
                    case "screen":
                        Put64(task+0x34,0);
                        Put(student+0x1B70,129);Put(student+0x1B74,1);Put(student+0x1B78,1);
                        int[] stats={18,15,4,2,1,1,5,3};
                        for(int j=0;j<8;j++)
                        {
                            int value=j<2?stats[j]:BitConverter.ToInt32(BitConverter.GetBytes((float)stats[j]),0);
                            long p=student+0x1B10+BaseAt(j)-56;
                            Put(p,value);Put(p+4,0);
                            if(j<2)Put(p-4,value);
                        }
                        for(int j=0;j<5;j++)Put(student+0x1B58+4*j,0);
                        for(int j=0;j<3;j++)Put(student+0x1BDC+8*j,0);
                        break;
                    case "verifyshadow":return Changes.Equal(original,Shadow());
                    case "deck":InitCards();SetCard(2,3,1);SetCard(4,7,2);break;
                    case "empty-hand":InitCards();break;
                    case "three-cards":InitCards();SetCard(0,11,1);SetCard(1,12,1);SetCard(2,14,1);break;
                    case "draw-card":SetCard(3,13,1);break;
                    case "card-alias":Put64(deck+72,Cell(0));break;
                    case "six-drawn":InitCards();for(int i=0;i<6;i++)SetCard(i,i,1);break;
                    case "old-effects":return CanPlay(0,6,65535) && CanPlay(2,131072,65535);
                    case "fixed-effects":return CanPlay(0,1,6) && CanPlay(2,65536,65535);
                    case "old-change":Put(Cell(0),6);break; // v1.4 replaced just the ID
                    case "old-passive":Put(Cell(2),8);break;
                    case "effect-shift":Put64(Cell(0)+8,Definition(1));break;
                    case "bad-card-link":Put64(Cell(0)+8,Definition(1)+4);break;
                    case "nil-card-link":Put64(Cell(0)+8,0);break;
                    case "bad-steps":Put(Definition(6)+1040,4);break;
                    case "bad-definition":Put(Definition(8)+1036,4);break;
                    case "pending-card":SetCard(3,12,3);break;
                    case "deck-loading":Put(deck+0x4190,0);break;
                    case "check-cards":return CheckCards();
                    case "move":Put(student+0x1D88,36);break;
                    case "swap":Put(student+0x1B70,111);break;
                    case "transition":Put64(task+0x90,0);break;
                    case "activate":Put64(task+0x90,student);Put64(host+8,task);break;
                    case "other":Put64(host+8,0);break;
                    case "notify":Put(task+0x38,1);break;
                    case "modeoff":Put64(task,0);break;
                    case "corrupt":Put64(student+0x1308,0);break;
                    case "outofrange":Put(task+0x38,12);break;
                    case "breaklink":Put64(task+0x28,0);break;
                    case "relink":
                        Put64(task+0x28,host+0x38);Put64(task,image+GameLink.BoardTable);
                        Put64(student+0x1308,image+GameLink.StudentTable);Put(task+0x38,0);break;
                }
                return true;
            }
        }
        private static void VerifyActiveBoard(GameLink link,Action<string> command)
        {
            command("verifyshadow");command("screen");
            var a=link.Snapshot();
            Ok(a.HasBoard && a.N(Student)==129 && a.N(Student+4)==1 && a.N(Student+8)==1,"active Akane, not stale Kaede");
            Ok(a.BoardTurn==0 && Changes.Month(a.BoardTurn)=="第 1 学年 · 4 月" && a.N(BoardPosition)==35,"calendar is not board node");
            Ok(Enumerable.Range(0,8).Select(j=>a.Effective(Student,j)).SequenceEqual(new[]{18,15,4,2,1,1,5,3}),"8 screenshot attributes");
            Ok(Enumerable.Range(0,3).All(j=>a.N(Shards+4*j)==0) && a.Skills(Student).All(v=>v==0),"shards and slots");
            var s=new EditSession(a);
            Reject(()=>s.Apply("no movement",g=>g.Data[BoardPosition]=0),"no accidental tile changes");
            Reject(()=>s.Apply("no year",g=>g.Data[YearIndex]=1),"year guard");
            Reject(()=>s.Apply("bad month",g=>g.Data[MonthIndex]=12),"month guard");
            Reject(()=>s.Apply("ID",g=>g.Data[Student]=16),"no id change");
            Reject(()=>s.Apply("gear",g=>g.Data[Student+20]^=1),"no equipment change");
            Reject(()=>s.Apply("flag",g=>g.Data[BoardFlag]=0),"no suspension flag change");
            s.Apply("board",g=>{g.SetLevel(Student,99);g.SetRank(Student,2);g.SetTotal(Student,2,955);
                g.SetShards(0,888);g.SetShards(1,999);g.SetShards(2,777);g.SetTurn(11);g.SetSkills(Student,Catalog.BuildIds[0]);});
            var b=link.Apply(a,s.Current);
            Ok(b.N(Student+4)==99 && b.N(Student+8)==2 && b.Effective(Student,2)==955 && b.N(Shards+4)==999,"live board edits");
            Ok(b.BoardTurn==11 && b.N(BoardPosition)==35 && b.N(BoardPosition+4)==34,"changes only month");
            Ok(b.Skills(Student).SequenceEqual(Catalog.BuildIds[0]),"live skills");
            command("verifyshadow");
            Ok(Changes.Equal(link.Revert().Data,a.Data),"live board revert without touching copy");
            CheckLiveHand(link,command);
            command("deck");a=link.Snapshot();
            Ok(a.ValidHand && a.OccupiedHand().Single()==2,"non-contiguous hand and reserved card");
            Reject(()=>a.Copy().ChangeHand(4,6),"reserved card");
            Reject(()=>new EditSession(a).Apply("reserved",g=>g.Data[Hand+16]=8),"no reserved card modification");
            s=new EditSession(a);s.Apply("card",g=>g.ChangeHand(2,6));b=link.Apply(a,s.Current);
            Ok(b.N(Hand+8)==6 && b.N(Hand+16)==7,"physical slot");
            link.Revert();command("verifyshadow");
            foreach(var mode in new[]{"transition","other","modeoff","corrupt","outofrange","breaklink"})
            {
                command(mode);
                var empty=link.Snapshot();
                Ok(!empty.HasBoard && empty.N(Student)==0 && !GameLink.Equivalent(a,empty),"no fallback "+mode);
                Reject(()=>empty.SetShards(1,99),"no absent student");
                Reject(()=>link.Apply(a,s.Current),"no write after "+mode);
                command("activate");command("relink");
                Ok(GameLink.Equivalent(a,link.Snapshot()),"fresh snapshot after "+mode);
            }
            foreach(var op in new[]{"move","swap","notify"})
            {
                a=link.Snapshot();var next=a.Copy();next.SetShards(1,888);
                command(op);
                Ok(!GameLink.Equivalent(a,link.Snapshot()),"detected "+op);
                Reject(()=>link.Apply(a,next),"stale "+op);
            }
            command("verifyshadow");
            Console.WriteLine("Board checks passed: active student, calendar, skills, cards, rollback, scene changes, old copy untouched.");
        }
        private static void VerifyCalendar()
        {
            for(int year=0;year<3;year++)
            for(int month=0;month<12;month++)
            {
                var x=Fixture();
                x.Data[YearIndex]=(byte)year;x.Data[MonthIndex]=(byte)month;
                int month1=(month+3)%12+1;
                Ok(x.HasBoard && Changes.Month(x.BoardTurn)=="第 "+(year+1)+" 学年 · "+month1+" 月","calendar");
                var y=x.Copy();y.SetTurn(12*year+(month+1)%12);
                Ok(Changes.Fields(x,y).Single().Offset==MonthIndex && y.N(BoardPosition)==35,"unchanged map");
                Reject(()=>y.SetTurn(12*((year+1)%3)),"calendar year lock");
            }
            var inactive=Fixture();inactive.Data[BoardFlag]=0;
            Ok(!inactive.HasBoard,"stale record on disk");
            Reject(()=>inactive.SetLevel(Student,5),"no edits to stale record");
            Reject(()=>inactive.SetTurn(17),"no calendar change on inactive save");
        }
    }
}