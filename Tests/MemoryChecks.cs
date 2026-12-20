using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using static V3Studio.GameData;

namespace V3Studio
{
    internal static partial class Verifier
    {
        // A synthetic, deterministic fixture. No copy of a user's files is required.
        internal static GameData Fixture()
        {
            var b=new byte[FileSize];
            void Set(int pos,int n)=>Buffer.BlockCopy(BitConverter.GetBytes(n),0,b,pos,4);
            void Text(int at,string s){var bytes=Encoding.UTF8.GetBytes(s);Buffer.BlockCopy(bytes,0,b,at,bytes.Length);}
            Text(0,"Danganronpa V3");Text(128,"TEST   /   01");Text(256,"12:34:56");
            b[0x580]=125;b[0x581]=2;b[0x582]=5;b[0x583]=16;b[0x584]=20;b[0x585]=42;
            for(int i=0;i<162;i++)Set(Roster+i*Stride+4,1);
            for(int j=0;j<7;j++)
            {
                int k=Bag+j*BagSize;Set(k,300);
                for(int r=0;r<300;r++)Set(k+8+20*r+4,-1);
            }
            Set(FloorRecord,12);Set(DungeonLevel,12);Set(DungeonLevel+4,12);
            var g=Load(b);
            g.SetGold(89000);
            int[] ids={1,16,111,110};
            for(int i=0;i<ids.Length;i++)
            {
                var person=Catalog.People[ids[i]];int slot=i%3;
                int p=Address(person.Index,slot);
                g.AddGraduate(person,slot,i%3,i);
                g.SetLevel(p,33+i);
                g.SetTotal(p,i+1,207+i);
                Buffer.BlockCopy(b,p,b,Team+Stride*i,Stride);
            }
            Buffer.BlockCopy(b,Team,b,Student,Stride);Set(Student+12,-1);Set(BoardFlag,1);Set(YearIndex,1);Set(MonthIndex,5);Set(BoardPosition,35);Set(BoardPosition+4,34);
            for(int i=0;i<10;i++)Set(Hand+4*i,-1);
            g.SetMaterial(2001,16);g.SetMaterial(2005,7);
            g.AddEquipment(1001,2);g.AddEquipment(1160,1);
            g.Equip(Team,4,g.Entries(4).First().Serial);
            g.SetShards(1,246);g.Validate();return g;
        }
        // The child only hosts a private, writable array of fixture data and three backlinks.
        // This code is never compiled into the WPF application.
        private static int Child()
        {
            var data=Fixture().Data;
            var storage=Marshal.AllocHGlobal(GameLink.Length+0xC000);
            long start=storage.ToInt64();
            try
            {
                long slot=start+GameLink.Length+32;
                Marshal.WriteInt64(new IntPtr(slot+104),0);Marshal.WriteInt64(new IntPtr(slot+112),0);
                Marshal.WriteInt64(new IntPtr(slot),start);
                Marshal.Copy(data,GameLink.Origin,storage,GameLink.Length);
                for(int j=0;j<3;j++)
                {
                    long link=slot+24+j*8;
                    Marshal.WriteInt64(new IntPtr(start+GameLink.Length+8*j),link);
                    Marshal.WriteInt64(new IntPtr(link),start+(j==0?0:j==1?0x20000:0x21000));
                }
                var board=new BoardFixture(start,data);
                using var rpg=new DungeonFixture(start,slot);
                using var clockFixture=new TestClock(slot);
                Console.WriteLine(slot);Console.Out.Flush();
                var commands=new StreamReader(Console.OpenStandardInput(),new UTF8Encoding(false,true),true);
                while(true)
                {
                    string op=commands.ReadLine();
                    if(op==null || op=="exit")break;
                    if(op=="detach")Marshal.WriteInt64(new IntPtr(slot),0L);
                    if(op=="unlink")Marshal.WriteInt64(new IntPtr(slot+32),0L);
                    if(op=="repair")Marshal.WriteInt64(new IntPtr(slot+32),start+0x20000);
                    if(op=="change")Marshal.WriteInt32(storage,Gold-GameLink.Origin,23001);
                    Console.WriteLine((board.Control(op) && rpg.Control(op) && clockFixture.Control(op)?"OK ":"FAIL ")+op);Console.Out.Flush();
                }
            }
            finally{Marshal.FreeHGlobal(storage);}
            return 0;
        }
        private static void MemoryTest()
        {
            string exe=Process.GetCurrentProcess().MainModule.FileName;
            var info=new ProcessStartInfo(exe,"--fixture-child"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true};
            using(var child=Process.Start(info))
            {
                try
                {
                    long address=long.Parse(child.StandardOutput.ReadLine());
                    var link=GameLink.ForTestChild(child,address);
                    void Command(string op)
                    {
                        child.StandardInput.WriteLine(op);child.StandardInput.Flush();
                        var ack=child.StandardOutput.ReadLine();Ok(ack=="OK "+op,"fixture command '"+ack+"'");
                    }
                    var before=link.Snapshot();
                    var seen=link.ReadAt;
                    Ok(GameLink.Equivalent(before,link.ReadCurrent()) && link.ReadAt==seen,"read-only monitor");
                    Ok(before.Live && before.CardCount==4 && before.N(Gold)==89000 && !before.Party().Any(),"no checkpoint party in board mode");
                    int actor=before.Graduates().First();
                    Ok(before.N(NextItem)==5 && before.N(Shards+4)==246,"remote inventory");
                    var s=new EditSession(before);
                    Reject(()=>s.Apply("addition",g=>g.AddEquipment(1001,1)),"remote new gear");
                    Reject(()=>s.Apply("materials",g=>g.SetMaterial(2011,1)),"remote new mat");
                    Reject(()=>s.Apply("struct",g=>g.AddGraduate(Catalog.People[5],0,2,0)),"remote new char");
                    Reject(()=>s.Apply("unsafe",g=>g.Data[Team+12]^=1),"slot switch");
                    Reject(()=>s.Apply("unsafe",g=>g.Data[Bag+4]^=1),"header");
                    Reject(()=>s.Apply("unsafe",g=>g.Data[CardFlags+53]^=2),"out of table");
                    Reject(()=>s.Apply("unsafe",g=>g.Data[CardFlags]^=0x20),"high flag");
                    Reject(()=>s.Apply("unsafe",g=>g.Data[YearIndex]=2),"remote year");
                    Reject(()=>link.Apply(before,Fixture()),"file to live");
                    s.Apply("remote",g=>{
                        g.SetGold(780012);g.SetLevel(actor,99);g.SetRank(actor,2);
                        g.SetTotal(actor,1,688);g.SetTotal(actor,4,619);
                        g.SetSkills(actor,Catalog.BuildIds[4]);g.Unlock(Catalog.People[4],7);
                        g.FillMaterials(false,99);g.SetTurn(19);g.SetShards(2,753);g.Boost(Student,900);
                    });
                    foreach(int j in new int[]{1,2,8,Changes.Fields(before,s.Current).Count})
                    {
                        link.SimulatedFailureAfter=j;
                        Reject(()=>link.Apply(before,s.Current),"fault injection "+j);
                        Ok(Changes.Equal(link.Snapshot().Data,before.Data),"rollback "+j);
                    }
                    link.SimulatedFailureAfter=-1;
                    var applied=link.Apply(before,s.Current);
                    Ok(Changes.Equal(applied.Data,s.Current.Data),"live transfer");
                    Ok(Changes.Equal(link.Snapshot().Data,s.Current.Data),"verify whole data");
                    Ok(applied.N(Gold)==780012 && applied.N(actor+4)==99 && applied.Effective(actor,1)==688,"graduate");
                    Reject(()=>link.Apply(before,s.Current),"stale copy");
                    Ok(link.CanRevert && link.RevertPreview().Count>0,"live undo preview");
                    Ok(Changes.Equal(link.Revert().Data,before.Data) && !link.CanRevert,"one-click undo");
                    Reject(()=>link.Revert(),"no duplicate undo");
                    link.Apply(before,s.Current);
                    Command("change");Ok(!GameLink.Equivalent(s.Current,link.ReadCurrent()),"monitor detects change");Reject(()=>link.Revert(),"no undo over playing");
                    Ok(link.Snapshot().N(Gold)==23001,"the child changed G");var updated=s.Current.Copy();updated.SetLevel(actor,91);
                    Reject(()=>link.Apply(s.Current,updated),"other data changed");
                    Ok(link.Snapshot().N(Gold)==23001,"no overwrite");
                    Command("unlink");Reject(()=>link.Snapshot(),"missing backlink");
                    Command("repair");Ok(link.Snapshot().N(Gold)==23001,"backlink repaired");
                    VerifyActiveBoard(link,Command);
                    VerifyDungeon(link,Command);
                    VerifyGacha(link,Command);
                    VerifyStoryLive(link,Command);
                    SpeedTest(child,address,Command);
                    Command("detach");Reject(()=>link.Snapshot(),"mode exited");
                    Console.WriteLine("Independent test process: read, write, rollback, stale state and mode checks passed.");
                }
                finally
                {
                    if(!child.HasExited)
                    {
                        child.StandardInput.WriteLine("exit");child.StandardInput.Close();
                        if(!child.WaitForExit(5000))throw new TimeoutException("fixture did not exit");
                    }
                }
            }
        }
    }
}