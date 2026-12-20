using System;
using System.IO;
using System.Linq;
using System.Text;
using static V3Studio.GameData;
using static V3Studio.GameLink;

namespace V3Studio
{
    internal static partial class Verifier
    {
        internal static GameData WithStory(GameData g)
        {
            byte[] b=g.Data;
            void Word(int p,int n){b[p]=(byte)n;b[p+1]=(byte)(n>>8);}
            Word(StoryVersion,7);Word(StoryVersion+8,4321);
            Word(Hero,0);Word(Logic,1);Word(ActionDifficulty,2);
            Array.Clear(b,256,1024);
            var line=Encoding.UTF8.GetBytes("黑白熊徽章 8 枚\n游玩时间 10:00:00");
            Buffer.BlockCopy(line,0,b,256,line.Length);
            Word(MonoSummary,8);Word(Mono,8);
            for(int i=0;i<256;i++)Word(GiftOrder+2*i,65535);
            for(int i=0;i<32;i++)b[GiftMissing+i]=255;
            g.SetExperience(48550);g.SetCoins(237);g.SetCasino(15000);g.SetFragments(21);
            g.SetPresent(0,6);g.SetPresent(1,1);g.SetPresent(141,7);g.SetPresent(142,4);g.SetPresent(129,2);
            for(int i=1;i<=15;i++){g.SetAffection(i,(i*27)%101);g.SetBond(i,false,i%7);}
            for(int i=0;i<15;i++)g.SetBond(i,true,i%4);
            foreach(int i in new[]{1,6,12,31,35})g.Learn(i);
            return Load(b);
        }
        private static void CheckStoryCopy(GameData a,string directory)
        {
            var e=new EditSession(a);
            e.Apply("supplies",b=>
            {
                b.SetCoins(a.H(Mono)==999?7:999);b.SetCasino(1500123);b.SetFragments(251);
                b.SetExperience(115000);b.SetBond(0,true,2);b.SetBond(15,false,5);
                b.SetAffection(15,99);b.SetPresent(129,123);b.Supply(true,99);b.Supply(false,10);b.Learn(47);
            });
            var t=e.Current;
            Ok(t.H(StoryLevel)==81 && t.H(SkillCapacity)==81 && t.H(FriendPoints)==251 && t.Learned(47),"story level, slots and learned skill");
            Ok(t.Quantity(129)==123 && t.Listed(142) && t.Listed(141) && t.Quantity(141)>=99,"ticket, vitamin and love key");
            Ok(t.Affection(15)==99 && t.Bond(15,false)==5 && t.Bond(0,true)==2,"separate bonds and affection");
            Ok(t.Quantity(113)==a.Quantity(113) && t.Quantity(95)==a.Quantity(95),"no reward or special button changes");
            Ok(t.Data.Skip(Origin).SequenceEqual(a.Data.Skip(Origin)),"story edits cannot affect bonus modes");
            Ok(t.N(MonoSummary)==t.H(Mono) && t.TextAt(256,1024).Contains(t.H(Mono).ToString()),"slot summary and wallet");
            Ok(Changes.Report(a,t).Count>5 && Changes.Fields(a,t).Count>6,"story preview");
            var path=Path.Combine(directory,"story-"+Guid.NewGuid().ToString("N")+".dat");
            StorageCheck(path,t);
            var copy=Path.Combine(directory,"main-copy-"+Guid.NewGuid().ToString("N")+".dat");
            StorageCheck(copy,a);
            if(SaveFiles.Running())Reject(()=>SaveFiles.Write(copy,a,t),"story file locked by running game");
            else
            {
                string backup=SaveFiles.Write(copy,a,t);
                Ok(Changes.Equal(SaveFiles.Open(copy).Data,t.Data),"write story on isolated slot");
                SaveFiles.Restore(copy,t.Data,backup);
                Ok(Changes.Equal(SaveFiles.Open(copy).Data,a.Data),"restore story and unrelated fields");
            }
            e.Undo();Ok(!e.Dirty && Changes.Equal(e.Current.Data,a.Data),"story undo");
            e.Redo();Ok(Changes.Equal(e.Current.Data,t.Data),"story redo");
        }
        private static void StorageCheck(string path,GameData g)
        {
            SaveFiles.Export(path,g);
            Ok(Changes.Equal(SaveFiles.Open(path).Data,g.Data),"round trip story export");
        }
        private static void CheckStory(string dir)
        {
            var a=WithStory(Fixture());Array.Clear(a.Data,Origin,Length);
            a=Load(a.Data);
            Ok(a.HasStory && a.CanEdit && !a.Ready && a.H(Mono)==237 && a.H(StoryLevel)==51,"main story without any bonus data");
            CheckStoryCopy(a,dir);
            var mainFile=Path.Combine(dir,"story-only.dat");StorageCheck(mainFile,a);
            Ok(SlotFile.Read(mainFile).ToString().Contains("Lv.51"),"story-only slot shows level");
            var foreign=a.Copy();
            Array.Clear(foreign.Data,256,1024);
            byte[] alt=Encoding.UTF8.GetBytes("Chapter 237 / Act 1");
            Buffer.BlockCopy(alt,0,foreign.Data,256,alt.Length);
            foreign.SetCoins(1);
            Ok(foreign.TextAt(256,1024)=="Chapter 237 / Act 1" && foreign.H(MonoSummary)==1,"unknown summary never overwrites chapter");
            var s=new EditSession(a);
            for(int i=1;i<=99;i++)
            {
                Ok(LevelFor(Threshold(i))==i && (i==1 || LevelFor(Threshold(i)-1)==i-1),"experience table "+i);
            }
            Ok(Threshold(99)==168500 && Threshold(75)==96500 && Threshold(6)==2500,"known level thresholds");
            foreach(int pos in new[]{0,256,MonoSummary+2,StoryLevel+2,Hero,GiftOrder,GiftStock+226,GiftMissing+27,
                KaedeBond+30,ShuichiBond,Love,Love+64,KnownTrial+6,EquippedTrial,GameData.Gold})
            {
                Reject(()=>s.Apply("tamper",d=>d.Data[pos]^=1),"protected story field "+pos);
            }
            Reject(()=>s.Apply("no collection mask",d=>d.Data[GiftStock+30]=5),"stock without presence");
            Reject(()=>s.Apply("unpaired XP",d=>d.Data[StoryLevel]++),"level without XP");
            Reject(()=>s.Apply("no summary",d=>d.Data[Mono]++),"coins without profile");
            Reject(()=>s.Apply("affinity",d=>d.SetAffection(0,1)),"protagonist");
            Reject(()=>s.Apply("affinity",d=>d.SetAffection(1,101)),"above 100");
            Reject(()=>s.Apply("reserved",d=>d.SetPresent(113,25)),"event reward");
            Reject(()=>s.Apply("wrong actor",d=>d.SetBond(15,true,2)),"self friendship");
            Reject(()=>s.Apply("skill",d=>d.Learn(48)),"outside skills");
            s.Apply("funds",d=>{d.SetCoins(0);d.SetCasino(MaxCasino);d.SetDifficulty(Logic,0);d.SetDifficulty(ActionDifficulty,1);});
            Ok(s.Current.H(MonoSummary)==0 && s.Current.H(Mono)==0 && s.Current.N(Casino)==MaxCasino &&
                s.Current.H(Logic)==0 && s.Current.H(ActionDifficulty)==1,"two-byte fields do not collide");
            var all=WithStory(Fixture());
            var both=new EditSession(all);
            both.Apply("combo",d=>{d.SetAffection(15,85);d.SetGold(100800);});
            Ok(Changes.Fields(all,both.Current).Count==2 && both.Current.Affection(15)==85,"mixed edits separated");
            Console.WriteLine("Main story, gifts, trial skills, bonds and Salmon checks passed.");
        }
        private static void VerifyStoryLive(GameLink bonus,Action<string> send)
        {
            send("story-enter");
            Reject(()=>bonus.ReadCurrent(),"prior bonus block during story");
            var reading=bonus.ReadLatest();var link=reading.Link;var before=reading.Data;
            Ok(link!=bonus && before.HasStory && !before.Ready && before.H(Mono)==237 && before.Quantity(141)==7,"main game object without bonus");
            var s=new EditSession(before);
            s.Apply("main",g=>
            {
                g.SetCoins(999);g.SetExperience(MaxXp);g.SetFragments(123);g.SetCasino(300000);
                g.SetAffection(1,100);g.SetBond(1,false,4);g.Learn(47);g.SetDifficulty(Logic,2);
                g.SetPresent(2,4);g.SetPresent(141,23);g.SetPresent(142,32);
            });
            var after=s.Current;
            foreach(int fault in new[]{1,4,Changes.Fields(before,after).Count})
            {
                link.SimulatedFailureAfter=fault;
                Reject(()=>link.Apply(before,after),"story interruption");
                Ok(Changes.Equal(before.Data,link.ReadCurrent().Data),"restore 16-bit fields and inventory");
            }
            link.SimulatedFailureAfter=-1;
            var saved=link.Apply(before,after);
            Ok(Changes.Equal(saved.Data,after.Data) && saved.H(StoryLevel)==99 && saved.Quantity(2)==4 && saved.Affection(1)==100,"story live apply");
            Ok(Changes.Equal(link.Revert().Data,before.Data),"story live revert");
            send("story-change");Reject(()=>link.Apply(before,after),"scene changed before write");
            send("story-leave");Reject(()=>link.Apply(before,after),"live story object detached");
            Ok(bonus.ReadLatest().Data.Ready,"back to bonus modes");
            Console.WriteLine("Main game live child checks passed.");
        }
    }
}
