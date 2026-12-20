#if GUICHECKS
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Globalization;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using System.Windows.Threading;
using static V3Studio.GameData;

namespace V3Studio
{
    public partial class Shell
    {
        private static GameData Example()
        {
            var g=Verifier.Fixture();
            byte[] b=g.Data;
            void Put(int off,int i)=>Buffer.BlockCopy(BitConverter.GetBytes(i),0,b,off,4);
            void Text(int off,int max,string value)
            {
                Array.Clear(b,off,max);
                var s=Encoding.UTF8.GetBytes(value);Buffer.BlockCopy(s,0,b,off,s.Length);
            }
            Text(128,128,"操作示例 / 合成数据");Text(256,1024,"10:00:00");
            g.SetGold(186000);
            for(int i=0;i<32;i++)g.Unlock(Catalog.Cards[i],(i%3==0)?7:1);
            g.SetMaterial(2007,29);g.SetMaterial(2011,5);g.SetMaterial(2009,61);
            Array.Clear(b,Student,Stride);
            Put(Student,129);Put(Student+4,1);Put(Student+8,1);Put(Student+12,-1);
            for(int j=0;j<5;j++)Put(Student+16+8*j,-1);
            Put(Student+60,18);Put(Student+72,15);Put(YearIndex,0);Put(MonthIndex,0);
            g.SetLevel(Student,1);g.SetRank(Student,1);g.SetShards(1,0);
            g.Validate();return Verifier.WithStory(g);
        }
        private static IEnumerable<T> Descendants<T>(DependencyObject node) where T:DependencyObject
        {
            if(node is T entry)yield return entry;
            for(int j=0;j<VisualTreeHelper.GetChildrenCount(node);j++)
            foreach(var child in Descendants<T>(VisualTreeHelper.GetChild(node,j)))yield return child;
        }
        [STAThread]
        public static int Main(string[] args)
        {
            if(args.Length==1 && args[0]=="--fixture-child")return Verifier.Main(args);
            Console.OutputEncoding=new UTF8Encoding(false);
            Thread.CurrentThread.CurrentCulture=CultureInfo.GetCultureInfo("zh-CN");
            Thread.CurrentThread.CurrentUICulture=CultureInfo.GetCultureInfo("zh-CN");
            try
            {
                var app=new Application();
                string dir=Path.GetFullPath(Path.Combine("work","ui-"+Guid.NewGuid().ToString("N").Substring(0,8)));
                Directory.CreateDirectory(dir);
                string file=Path.Combine(dir,"SAVE-DATA03.dat");
                var demo=Example();
                SaveFiles.BackupHome=Path.Combine(dir,"Backups");
                using(var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write))f.Write(demo.Data,0,FileSize);
                var w=new Shell(file);
                int width=1210,height=946;
                void Layout()
                {
                    var r=w.CanvasRoot;
                    r.Measure(new Size(width,height));r.Arrange(new Rect(0,0,width,height));r.UpdateLayout();
                    w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));r.UpdateLayout();
                }
                void Image(string name)
                {
                    Layout();
                    var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(w.CanvasRoot);
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
                    using(var f=File.Create(Path.Combine(dir,name+".png")))png.Save(f);
                }
                void Assert(bool ok,string title)
                {
                    if(!ok)throw new InvalidOperationException(title+" "+w.ModalTitle.Text);
                    Console.WriteLine("PASS: "+title);
                }
                void Click(string label)
                {
                    Layout();
                    DependencyObject scope=w.InOverlay?(DependencyObject)w.Overlay:w.CanvasRoot;
                    var button=Descendants<Button>(scope).FirstOrDefault(b=>b.IsEnabled && b.Content as string==label);
                    if(button==null)throw new InvalidOperationException("Button disabled or missing: "+label);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));Layout();
                }
                TextBox Field(string name)=>Descendants<TextBox>(w.Body).First(x=>AutomationProperties.GetName(x).StartsWith(name));
                void Pick(int id)
                {
                    Layout();
                    var card=Descendants<Button>(w.Overlay).Single(b=>b.IsEnabled &&
                        AutomationProperties.GetName(b).StartsWith("添加手牌 · "+Catalog.BoardCards[id]+" · "));
                    card.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,card));Layout();
                }
                ComboBox Held(int index)=>Descendants<ComboBox>(w.Body)
                    .Single(c=>AutomationProperties.GetName(c)=="第 "+index+" 张手牌");
                Button AddButton()=>Descendants<Button>(w.Body).Single(b=>b.Content as string=="添加手牌");
                Console.WriteLine("Example: "+dir);
                Assert(SamePath(w.selected.File,file) && !w.Dirty && !w.Live,"isolated sample");
                foreach(Tab t in Enum.GetValues(typeof(Tab)))
                {
                    w.Jump(t);Image(((int)t+1).ToString("00")+"-"+t);
                }
                foreach(int language in new[]{2,1,3})
                {
                    w.Languages.SelectedIndex=language;
                    foreach(Tab t in Enum.GetValues(typeof(Tab)))
                    {
                        w.Jump(t);Layout();
                        Assert(!w.InOverlay && !w.Dirty && w.Heading.Text==names[(int)t] && w.Body.Content!=null,
                            "localized view "+Locale.Cultures[language]+" / "+t);
                        if(language==2)
                        {
                            var leftover=Descendants<TextBlock>(w.Body).Select(x=>x.Text)
                                .Where(x=>x!=null && x.Any(c=>c>=0x4e00 && c<=0x9fff) && !x.Contains("操作示例") && !x.Contains("游玩时间"))
                                .Distinct().Take(4).ToArray();
                            if(leftover.Length!=0)throw new Exception("Unexpected English UI fallback "+t+": "+string.Join(" / ",leftover));
                        }
                    }
                }
                w.Languages.SelectedIndex=0;
                w.Jump(Tab.Story);Layout();Click("升至 99 级");
                Assert(w.D.N(Experience)==MaxXp && w.D.H(SkillCapacity)==99,"level button updates experience and slots");
                Field("赌场代币").Text="999999999";
                w.Languages.SelectedIndex=2;Layout();
                Assert(w.D.N(Casino)==MaxCasino && w.Heading.Text=="Story & trials" && w.Dirty,"English preserves all staged changes");
                Image("StoryEN");Click("Trial skills");Image("TrialEN");Click("Learn all");
                Assert(w.D.Learned(47) && w.D.H(FriendPoints)==21,"learn all via UI, keep FP unchanged");
                Click("Bonds");Image("BondsEN");Click("Resources");
                w.Jump(Tab.Gifts);Image("GiftsEN");
                w.Jump(Tab.Salmon);Image("SalmonEN");
                Assert(StoryCatalog.Presents[141].Name=="Date Ticket" && Catalog.Name(129)=="Akane Owari","localized identities by ID");
                Click("All to 100");Click("Supplies × 99");Click("Review & save");Image("StoryReviewEN");
                Assert(w.D.Quantity(141)==99 && w.D.Affection(15)==100 && w.InOverlay,"salmon supplies in draft");
                Click("Back to editor");w.Languages.SelectedIndex=1;Layout();Image("SalmonTW");
                Assert(w.Heading.Text=="紅鮭魚模式" && w.Dirty,"traditional Chinese UI");
                w.Languages.SelectedIndex=3;Layout();Image("SalmonJP");
                Assert(w.Heading.Text=="紅鮭団" && w.Dirty,"Japanese UI");
                w.Languages.SelectedIndex=0;Layout();
                Assert(w.Dirty && w.D.Affection(15)==100 && w.D.Quantity(141)==99,"four languages same draft");
                w.OpenPath(file);w.Jump(Tab.Story);Click("羁绊阶段");Image("StoryBonds");
                Click("辩论技能");Image("StorySkills");Click("资源与等级");
                w.Jump(Tab.Gifts);Layout();Field("搜索名称").Text="外出票";Layout();
                Click("+10");Assert(w.D.Quantity(141)==17,"filter and top up a gift");w.Undo();Layout();
                Field("搜索名称").Text="";Layout();Click("常规礼物各 10");
                Assert(w.D.Quantity(1)==10 && w.D.Quantity(141)==7,"bulk supply preserves date tickets");
                w.Undo();w.Jump(Tab.Board);Layout();
                Assert(w.D.HasBoard && w.D.N(Student)==129 && w.D.BoardTurn==0,"suspended student and month");
                Assert(w.D.NextHandSlot==0 && AddButton().IsEnabled,"empty suspended hand has add button");
                Click("添加手牌");Pick(0);
                Assert(w.Dirty && w.D.HandState(0)==1 && w.D.HandId(0)==0 && Held(1).SelectedIndex==0,"zero-move can be first card");
                Click("预览并写入");
                Assert(Descendants<TextBlock>(w.ModalContent).Any(t=>t.Text=="空位") && Changes.Equal(demo.Data,File.ReadAllBytes(file)),
                    "offline preview shows the new card, file untouched");
                Click("返回编辑");w.Undo();Layout();
                Assert(!w.Dirty && w.D.NextHandSlot==0,"undo to empty hand");
                Click("三色各 999");
                var month=Descendants<ComboBox>(w.Body).First(x=>AutomationProperties.GetName(x)=="本学年的月份");
                month.SelectedIndex=2;
                Field("臂力").Text="830";Click("预览并写入");
                Assert(w.InOverlay && w.D.N(BoardPosition)==35 && w.D.N(MonthIndex)==2 && w.D.Total(Student,2)==830,"month no longer changes tile");
                Assert(w.D.N(Shards+8)==999,"offline shards");
                if(SaveFiles.Running())Assert(Descendants<Button>(w.Overlay).Any(x=>x.Content as string=="备份并写入" && !x.IsEnabled),"game blocks file replacement");
                w.CloseModal();w.OpenPath(file);
                var exe=Process.GetCurrentProcess().MainModule.FileName;
                using(var p=Process.Start(new ProcessStartInfo(exe,"--fixture-child"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardInput=true}))
                {
                    try
                    {
                        long slot=long.Parse(p.StandardOutput.ReadLine());
                        void Send(string command)
                        {
                            p.StandardInput.WriteLine(command);p.StandardInput.Flush();
                            if(p.StandardOutput.ReadLine()!="OK "+command)throw new InvalidOperationException("Child: "+command);
                        }
                        Send("screen");Send("clock-run");
                        w.ClearState();w.connection=GameLink.ForTestChild(p,slot);
                        w.clock=GameLink.GameClock.ForFixture(p,slot);
                        w.session=new EditSession(w.connection.Snapshot());
                        w.tab=Tab.Board;w.Draw();Image("BoardLive");
                        Assert(w.D.BoardTurn==0 && w.D.N(Student)==129 && Field("集中力").Text=="15" && Field("幸运").Text=="3","current Akane on live screen");
                        Click("三色各 999");Field("智力").Text="672";
                        Click("预览并应用");
                        Assert(w.InOverlay && w.connection.Snapshot().N(Shards)==0,"no auto write before review");
                        Click("确认应用到游戏");Click("知道了");
                        var now=w.connection.Snapshot();
                        Assert(now.N(Shards)==999 && now.Total(Student,4)==672 && !w.Dirty,"confirmed board changes in isolated child");
                        w.Jump(Tab.Link);Click("回退上次实时写入");Click("确认回退");
                        Assert(w.D.Total(Student,4)==1 && w.D.N(Shards)==0,"rollback via actual button");
                        Send("verifyshadow");
                        void Poll()
                        {
                            var link=w.connection;int version=w.epoch;
                            GameLink.Reading reading=null;Exception problem=null;
                            try{reading=link.ReadLatest(w.stale);}catch(Exception ex){problem=ex;}
                            w.ObserveReading(version,link,reading,problem);Layout();
                        }
                        void Details()
                        {
                            Layout();
                            var edit=Descendants<Button>(w.Body).Where(b=>b.IsEnabled && b.Content as string=="编辑  →").ElementAt(1);
                            edit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,edit));Layout();
                        }
                        bool HasText(string val)=>Descendants<TextBlock>(w.Body).Any(x=>x.Text==val);
                        w.Jump(Tab.Board);Send("three-cards");Poll();
                        Assert(HasText("3 / 5") && Held(1).SelectedIndex==11 && Held(2).SelectedIndex==12 &&
                            Held(3).SelectedIndex==14 && AddButton().IsEnabled,"three screenshot cards and two empty slots");
                        height=772;Image("HandThree");
                        Click("添加手牌");
                        Assert(w.InOverlay && Descendants<Button>(w.Overlay).Count(b=>AutomationProperties.GetName(b).StartsWith("添加手牌 · "))==16,
                            "all 16 card types shown");
                        Image("HandPicker");width=940;height=590;Image("SmallHandPicker");
                        Assert(Descendants<Button>(w.ModalContent).All(c=>c.TranslatePoint(new Point(0,c.ActualHeight),w.ModalButtons).Y<=0),
                            "all choices visible at minimum window size");
                        Click("返回编辑");Assert(!w.Dirty,"cancel leaves original hand");
                        Click("＋  空位");Pick(8);
                        Assert(w.D.HandId(3)==8 && w.D.NextHandSlot==4 && w.connection.Snapshot().HandState(3)==0,"first empty slot is draft only");
                        Click("添加手牌");Pick(14);
                        Assert(w.D.HandId(4)==14 && HasText("5 / 5") && !AddButton().IsEnabled,"full hand disables additions");
                        Image("SmallFullHand");w.Undo();Layout();Assert(AddButton().IsEnabled,"undo to reopen a free slot");
                        w.Redo();Layout();Assert(!AddButton().IsEnabled,"redo respects cap");
                        Held(2).SelectedIndex=15;Layout();Assert(HasText("下个格子效果翻倍"),"changing card refreshes effect");
                        width=1210;height=772;Image("FullHand");
                        Click("预览并应用");Image("HandReview");
                        Assert(Descendants<TextBlock>(w.ModalContent).Count(t=>t.Text=="空位")==2 &&
                            w.connection.Snapshot().OccupiedHand().Count()==3,"one review row per new card");
                        Click("确认应用到游戏");
                        Assert(Descendants<TextBlock>(w.Overlay).Any(t=>t.Text.Contains("已回读核对 3 张手牌") && t.Text.Contains("自动触发")),
                            "read-back confirmation distinguishes automatic cards");
                        Image("HandApplied");Click("知道了");Send("check-cards");
                        Assert(w.D.OccupiedHand().Select(w.D.HandId).SequenceEqual(new[]{11,15,14,8,14}) &&
                            !w.Dirty && !AddButton().IsEnabled,"confirm replacement plus two additions");
                        w.Jump(Tab.Link);Click("回退上次实时写入");Click("确认回退");w.Jump(Tab.Board);Layout();
                        Assert(w.D.OccupiedHand().Select(w.D.HandId).SequenceEqual(new[]{11,12,14}) && AddButton().IsEnabled,
                            "revert returns all three cards and free slots");
                        Send("old-change");Send("old-passive");Poll();
                        Assert(HasText("实际效果 · 跳高") && HasText("实际效果 · 成功") && !w.Dirty,"old version mismatch shown without automatic changes");
                        Image("HandMismatch");Click("按牌面修复");
                        Assert(w.Dirty && HasText("前进 6 格") && HasText("自动 · 抵消绝望格"),"repair draft uses visible card names");
                        Send("old-effects");Click("预览并应用");Image("HandRepair");
                        Assert(Descendants<TextBlock>(w.ModalContent).Count(t=>t.Text.Contains("修复效果"))==2,"show both repair rows");
                        Click("确认应用到游戏");Click("知道了");Send("fixed-effects");Send("check-cards");
                        Assert(!w.Dirty && !w.D.OccupiedHand().Any(w.D.EffectMismatch),"repair read back after confirmation");
                        Send("six-drawn");Poll();
                        Assert(w.D.ResolvingDraw && !w.D.ValidHand && Descendants<TextBlock>(w.Body).Any(t=>t.Text.Contains("额外抽到的牌")),
                            "give specific message while selecting five of six cards");
                        Send("three-cards");Poll();
                        Click("添加手牌");Pick(9);Send("draw-card");Poll();
                        Assert(w.stale && w.Dirty && !w.reviewButton.IsEnabled,"game draw invalidates the old hand draft");
                        Click("重新读取");Click("放弃草稿");
                        Assert(!w.stale && !w.Dirty && w.D.HandId(3)==13,"reloading shows the game's actual new card");
                        Send("bad-card-link");Poll();
                        Assert(!w.D.ValidHand && w.D.HasBoard && !Descendants<Button>(w.Body).Any(b=>b.Content as string=="添加手牌"),
                            "unverified effect link blocks the hand only");
                        Send("empty-hand");Poll();height=946;
                        Assert(w.D.NextHandSlot==0 && AddButton().IsEnabled,"empty live hand remains editable");
                        w.Jump(Tab.Board);Send("rpg");Poll();
                        int second=Team+Stride,master=w.D.Master(second);
                        Assert(w.tab==Tab.Dungeon && w.D.InDungeon && HasText("终里赤音") && !HasText("最原终一")
                            && HasText("223 / 245") && HasText("210 / 294"),"actual dungeon lineup over old checkpoint");
                        Image("DungeonLive");Details();
                        Assert(w.dungeonDetail==second && HasText("终里赤音") && Field("等级").Text=="99"
                            && HasText("223 / 245") && HasText("210 / 294") && HasText("225") && HasText("226")
                            && Field("耐力").Text=="188" && Field("幸运").Text=="174","unit details include actual and pre-gear stats");
                        Image("ActiveMember");
                        Click("恢复状态");Click("预览并应用");
                        Assert(w.InOverlay && w.connection.ReadCurrent().N(second+56)==223,"isolated party preview makes no changes");
                        Click("确认应用到游戏");Click("知道了");
                        Assert(w.D.N(second+56)==245 && w.D.N(second+68)==294 && w.D.N(master+56)==245,"recover only the deployed unit");
                        Send("rpg-shadow");
                        w.Jump(Tab.Link);Click("回退上次实时写入");Click("确认回退");
                        Assert(w.D.N(second+56)==223 && w.D.N(master+56)==245,"independent current health restored");
                        w.Jump(Tab.Dungeon);Details();Send("hurt");Poll();
                        Assert(w.dungeonDetail==second && HasText("131 / 245"),"health auto-updates in the detail view");
                        Field("臂力").Text="778";Send("swap-party");Poll();
                        Assert(w.stale && w.Dirty && Field("臂力").Text=="778" && !w.reviewButton.IsEnabled && w.SourceTitle.Text=="上次读取" && ((TextBlock)w.liveBadge.Child).Text=="上次读取","old team draft kept but cannot submit");
                        Image("ChangedParty");
                        Click("重新读取");Click("返回编辑");
                        Assert(w.stale && w.Dirty && Field("臂力").Text=="778","cancel discard");
                        Click("重新读取");Click("放弃草稿");
                        Assert(!w.stale && !w.Dirty && w.dungeonDetail==0 && w.D.N(Team)==129 && w.D.N(second)==111,"read new party after confirmation");
                        Send("swap-party");Send("rest");Poll();Details();Send("swap-party");Poll();
                        Assert(w.dungeonDetail==0 && w.D.N(second)==111 && !w.stale,"identity change leaves old details");
                        Send("swap-party");Poll();
                        var sameLink=w.connection;var oldRead=sameLink.ReadLatest();int oldEpoch=w.epoch;
                        Send("relocate-identical");Click("重新读取");
                        Assert(w.connection!=sameLink && !w.stale && !w.connection.CanRevert,"F5 reconnects and clears foreign undo target");
                        var updated=w.connection;w.ObserveReading(oldEpoch,sameLink,oldRead,null);
                        Assert(w.connection==updated,"late poll never replaces newer data");
                        Send("return");Poll();Send("detach");Poll();
                        Assert(w.waiting && w.stale && w.monitor.IsEnabled && !w.reviewButton.IsEnabled && ((TextBlock)w.liveBadge.Child).Text=="正在重试","between modes retries automatically");
                        Click("重新读取");Assert(!w.InOverlay && w.waiting,"manual refresh while loading does not block retry");
                        Image("Retry");Send("return");Poll();
                        Assert(!w.waiting && !w.stale && w.D.N(second)==129 && w.SourceTitle.Text=="实时数据","automatic recovery after transition");
                        Send("bad-hero");Poll();Assert(w.stale && w.waiting && w.D.N(second)==129,"bad member never exposes stale checkpoint");
                        Send("rpg-repair");Poll();Send("rpg-shadow");
                        width=940;height=590;Image("SmallParty");Details();Image("SmallMember");Click("返回队伍");
                        width=1210;height=946;
                        Send("draw-open");Poll();Layout();
                        Assert(w.tab==Tab.Draws && w.D.Gacha.Ready && Field("持有 G").Text=="400000","active draw selector opens on connect");
                        DateTime drawTime=new DateTime(2026,10,22,5,14,30,DateTimeKind.Utc);
                        void Record(DrawSample sample){w.TakeSample(sample,drawTime=drawTime.AddSeconds(12));Layout();}
                        Record(w.connection.ReadDraw());Image("DrawSelector");
                        Assert(w.drawLog.Batches.Count==0,"pre-connection receipt ignored");
                        Assert(HasText("Lv.4") && HasText("N  85.0%") && HasText("S  14.5%") && HasText("U  0.5%"),"machine level and odds from live selector");
                        Click("查看上批 · 未计入");Click("关闭");
                        Send("draw-legacy");Poll();Record(w.connection.ReadDraw());Image("DrawRepair");
                        Assert(HasText("等待同步 G") && HasText("S  14.5%") && w.drawLog.Batches.Count==0,"legacy balance keeps odds and suspends statistics");
                        Click("按钱包同步");Click("预览并应用");Image("DrawReview");
                        Click("确认应用到游戏");Click("知道了");
                        Assert(!w.D.GoldMismatch && w.D.N(Gold)==880002 && w.connection.ReadDraw().G==880002,"wallet repair verified on child");
                        Send("draw-open");Poll();Record(w.connection.ReadDraw());Send("draw-debit");Record(w.connection.ReadDraw());Poll();
                        Assert(w.drawLog.Batches.Count==1 && !Field("持有 G").IsEnabled,"busy prevents editing during debit");
                        Send("draw-idle");Record(w.connection.ReadDraw());Poll();
                        Assert(w.drawLog.Batches.Count==1 && Field("持有 G").IsEnabled,"one ten pull, then idle");
                        foreach(var op in new[]{"draw-one","draw-two","draw-ten"})
                        {
                            Send(op);Record(w.connection.ReadDraw());Send("draw-idle");Record(w.connection.ReadDraw());Poll();
                        }
                        Assert(w.FilterDraws().Length==4,"four batches in UI history");
                        var machineLevels=Descendants<ComboBox>(w.Body).Single(x=>AutomationProperties.GetName(x)=="抽卡机等级");
                        machineLevels.SelectedIndex=3;Layout();Assert(!w.FilterDraws().Any(),"exclude other machine levels");
                        machineLevels.SelectedIndex=4;Layout();Assert(w.FilterDraws().Length==4,"filter by purchase level");
                        machineLevels.SelectedIndex=0;Layout();
                        Image("Gacha");Click("详情 →");Image("GachaDetail");
                        Assert(Descendants<TextBlock>(w.ModalContent).Any(t=>t.Text=="U  0.5%"),"details show the purchase odds");Click("关闭");
                        Field("搜索角色").Text="终里";Layout();Assert(w.FilterDraws().Length==2,"character filter includes matching batches");
                        Field("搜索角色").Text="";Layout();
                        w.Languages.SelectedIndex=2;Layout();Image("GachaEN");Click("Details →");Image("GachaDetailEN");Click("Close");
                        width=940;height=590;Image("SmallGachaEN");w.Jump(Tab.Dungeon);Image("SmallDungeonEN");
                        w.Jump(Tab.Draws);w.Languages.SelectedIndex=3;Image("SmallGachaJP");
                        w.Languages.SelectedIndex=0;Layout();width=1210;height=946;
                        Click("清空记录");Click("取消");Assert(w.drawLog.Batches.Count==4,"cancel keeps draw history");
                        Click("清空记录");Click("确认清空");Assert(w.drawLog.Batches.Count==0,"cleared synthetic draw history");
                        Send("draw-exit");Poll();w.Jump(Tab.Dungeon);
                        Send("rpg-exit");Poll();
                        Assert(w.D.HasBoard && !w.D.InDungeon && !w.D.Party().Any() && w.tab==Tab.Board,"dungeon exit returns to verified live board");
                        w.Jump(Tab.Speed);Layout();
                        Assert(!w.clock.IsRunning && w.clock.Updates==0,"clock starts in read-only mode");
                        Click("1.5×");Click("启用倍速");
                        Assert(w.clock.IsRunning && w.clock.Target==1.5 && w.StopSpeed.Visibility==Visibility.Visible,"speed enable and sidebar");
                        for(int j=0;j<6;j++){Thread.Sleep(160);w.ReadMeter(null,EventArgs.Empty);}
                        Image("SpeedActive");
                        Assert(w.observedFps>65 && w.observedFps<110 && w.clock.Updates>0,"rate measurement reflects running child");
                        Click("2×");Click("切换至 2×");Assert(w.clock.Target==2,"switch speed while enabled");
                        CheckBox ResumeDefault()=>Descendants<CheckBox>(w.Body).Single(c=>c.Content as string=="修改或回退成功后恢复倍速");
                        void BoardReview()
                        {
                            w.Jump(Tab.Board);Click("三色各 999");Click("预览并应用");
                        }
                        void UndoEdit()
                        {
                            w.Jump(Tab.Link);Click("回退上次实时写入");Click("确认回退");
                        }
                        void StartDouble()
                        {
                            w.Jump(Tab.Speed);Layout();
                            if(w.clock==null || w.clock.ProcessId!=p.Id)throw new InvalidOperationException("Missing isolated test clock");
                            Click("2×");Click("启用倍速");
                        }
                        w.Jump(Tab.Board);Click("添加手牌");Pick(11);Click("预览并应用");Click("确认应用到游戏");Click("知道了");
                        Assert(w.D.HandId(0)==11 && w.clock.Target==2,"adding a card preserves speed");
                        UndoEdit();Assert(w.D.NextHandSlot==0 && w.clock.Target==2,"reverting a card preserves speed");
                        w.Jump(Tab.Speed);Layout();
                        Assert(ResumeDefault().IsChecked==true,"restore-after-edit defaults on without starting acceleration");
                        Click("3×");BoardReview();
                        Assert(w.pendingResume?.IsChecked==true && w.pendingResume.Content.ToString().Contains("2×")
                            && w.clock.Target==2 && w.connection.Snapshot().N(Shards)==0,"preview uses current 2x instead of pending 3x");
                        Image("ResumePreview");
                        width=940;height=590;Image("SmallResume");
                        Assert(w.pendingResume.TranslatePoint(new Point(0,w.pendingResume.ActualHeight),w.ModalButtons).Y<=0,
                            "small window leaves the restore choice above the confirmation buttons");
                        width=1210;height=946;
                        Click("返回编辑");
                        Assert(w.pendingResume==null && w.clock.Target==2 && w.Dirty,"cancel preserves active speed and draft");
                        Click("预览并应用");Click("确认应用到游戏");
                        Assert(w.clock.Target==2 && w.clock.IsRunning && w.selectedRate==3 && w.D.N(Shards)==999
                            && w.StatusMain.Text.Contains("已恢复 2×") && !w.Dirty,"apply resumes exact original target after verification");
                        Click("知道了");long afterApply=w.clock.Updates;Thread.Sleep(160);
                        Assert(w.clock.Updates>afterApply && w.connection.Snapshot().N(Shards)==999,"resumed worker is advancing the independent process");
                        w.Jump(Tab.Link);Click("回退上次实时写入");
                        Assert(w.pendingResume?.IsChecked==true && w.clock.Target==2,"revert preview does not pause");
                        Click("取消");Assert(w.clock.Target==2 && w.connection.CanRevert,"cancel revert keeps speed and undo");
                        UndoEdit();
                        Assert(w.D.N(Shards)==0 && w.clock.Target==2 && !w.InOverlay && !w.connection.CanRevert,
                            "revert also resumes 2x");
                        Send("rpg");Poll();w.Jump(Tab.Dungeon);
                        Click("全队恢复");Click("预览并应用");Click("确认应用到游戏");Click("知道了");
                        Assert(w.D.N(second+56)==245 && w.clock.Target==2,"dungeon health and active speed after apply");
                        w.Jump(Tab.Link);Click("回退上次实时写入");w.pendingResume.IsChecked=false;Click("确认回退");
                        Assert(w.D.N(second+56)==223 && w.clock.Target==1 && w.resumeAfterEdit,"revert opt-out applies to one operation only");
                        Send("rpg-exit");Poll();StartDouble();ResumeDefault().IsChecked=false;BoardReview();
                        Assert(w.pendingResume?.IsChecked==false && w.clock.Target==2,"window preference remembered in preview");
                        Click("确认应用到游戏");Click("知道了");
                        Assert(w.clock.Target==1 && w.D.N(Shards)==999,"unchecked option leaves clock off");
                        UndoEdit();Assert(w.clock.Target==1 && w.D.N(Shards)==0,"revert at 1x never starts speed");
                        StartDouble();BoardReview();w.pendingResume.IsChecked=true;
                        Click("确认应用到游戏");Click("知道了");
                        Assert(!w.resumeAfterEdit && w.clock.Target==2,"one-time opt-in does not alter default");
                        UndoEdit();StartDouble();ResumeDefault().IsChecked=true;BoardReview();w.StopAcceleration();
                        Assert(w.pendingResume?.IsChecked==false && !w.pendingResume.IsEnabled,"stopping while preview is open cancels auto-resume");
                        Click("确认应用到游戏");Click("知道了");
                        Assert(w.clock.Target==1 && w.D.N(Shards)==999,"manual stop wins at confirmation");
                        UndoEdit();BoardReview();
                        Assert(w.pendingResume==null && w.selectedRate==2,"normal speed does not offer implicit activation");
                        Click("确认应用到游戏");Click("知道了");
                        Assert(w.clock.Target==1 && !w.clock.IsRunning,"inactive clock cannot start from pending preset");
                        UndoEdit();StartDouble();BoardReview();
                        w.connection.SimulatedFailureAfter=1;
                        Click("确认应用到游戏");w.connection.SimulatedFailureAfter=-1;
                        Assert(w.ModalTitle.Text=="操作未完成" && w.clock.Target==1 && w.Dirty && w.connection.Snapshot().N(Shards)==0,
                            "interrupted edit stays at normal speed with draft intact and data rolled back");
                        Click("知道了");Click("重新读取");Click("放弃草稿");
                        StartDouble();
                        var snapshot=w.connection.Snapshot();var desired=snapshot.Copy();desired.SetShards(0,321);
                        var choice=w.ResumeChoice();w.pendingResume=null;int calls=0;
                        w.CompleteLiveEdit(()=>
                        {
                            calls++;
                            Assert(!w.clock.IsRunning && w.clock.Target==1,"clock is stopped during the write");
                            var data=w.connection.Apply(snapshot,desired);
                            Send("clock-other");return data;
                        },choice,"已核对","测试");
                        Layout();
                        Assert(calls==1 && w.clock.Target==1 && !w.Dirty && w.D.N(Shards)==321
                            && w.connection.CanRevert && w.ModalTitle.Text=="已应用到游戏"
                            && Descendants<TextBlock>(w.ModalContent).Any(b=>b.Text.Contains("倍速未恢复")),
                            "lost timer never retries a verified write or misreports the result");
                        Send("clock-repair");Click("知道了");UndoEdit();
                        Assert(w.clock.Target==1 && w.D.N(Shards)==0,"no delayed auto-start after timer repair");
                        foreach(double speed in GameLink.GameClock.Choices.Skip(1))
                        {
                            w.Jump(Tab.Speed);Click(Rate(speed));Click("启用倍速");
                            w.Jump(Tab.Board);Click("八维 999");Click("三色各 999");Click("预览并应用");
                            if(speed==1.25)
                            {
                                width=940;height=590;Image("LongPreview");
                                var list=Descendants<ScrollViewer>(w.ModalContent).First(s=>s.ScrollableHeight>0);
                                list.ScrollToEnd();Layout();
                                Assert(list.VerticalOffset>0 && w.pendingResume.TranslatePoint(new Point(0,w.pendingResume.ActualHeight),w.ModalButtons).Y<=0,
                                    "long changes scroll independently of the restore choice");
                                width=1210;height=946;
                            }
                            Click("确认应用到游戏");Click("知道了");
                            Assert(w.D.N(Shards)==999 && w.clock.Target==speed && SpinWait.SpinUntil(()=>w.clock.Updates>0,1000),
                                "worker resumes after multi-field apply at "+Rate(speed));
                            UndoEdit();
                            Assert(w.D.N(Shards)==0 && w.clock.Target==speed && SpinWait.SpinUntil(()=>w.clock.Updates>0,1000),
                                "worker resumes after multi-field revert at "+Rate(speed));
                            w.StopAcceleration();
                        }
                        StartDouble();BoardReview();Click("确认应用到游戏");Click("知道了");
                        w.connection.SimulatedFailureAfter=1;UndoEdit();w.connection.SimulatedFailureAfter=-1;
                        Assert(w.ModalTitle.Text=="操作未完成" && w.clock.Target==1 && w.connection.CanRevert && w.connection.Snapshot().N(Shards)==999,
                            "interrupted revert stops speed and preserves undo target");
                        Click("知道了");UndoEdit();
                        Assert(w.clock.Target==1 && w.D.N(Shards)==0,"retrying revert at normal speed leaves speed off");
                        using(var other=GameLink.GameClock.ForFixture(p,slot))
                        {
                            other.Set(2);w.Jump(Tab.Speed);Layout();
                            Assert(!w.enableSpeed.IsEnabled && w.rateText.Text=="未启用" && w.clockHint.Text.Contains("另一个工坊窗口"),
                                "second window identifies the existing controller");
                            BoardReview();
                            Assert(w.pendingResume==null && other.IsRunning && Descendants<TextBlock>(w.ModalContent).Any(t=>t.Text.Contains("原窗口恢复")),
                                "preview cannot take over another window's acceleration");
                            Click("返回编辑");Click("重置");Click("放弃草稿");
                            w.Jump(Tab.Speed);Layout();other.Stop();w.ReadMeter(null,EventArgs.Empty);
                            Assert(w.enableSpeed.IsEnabled && !w.clock.IsRunning && w.rateText.Text=="1×","can enable manually after old controller releases");
                        }
                        StartDouble();
                        Click("恢复 1×");Assert(!w.clock.IsRunning && w.clock.Target==1,"restore button");
                        Click("启用倍速");w.Jump(Tab.Board);Layout();
                        Field("体力").Text="483";
                        w.StopSpeed.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,w.StopSpeed));
                        Assert(!w.clock.IsRunning && w.Dirty && Field("体力").Text=="483","quick stop keeps pending draft");
                        w.Draw();w.Jump(Tab.Speed);Click("启用倍速");
                        var controller=w.clock;w.Disconnect();
                        Assert(!controller.IsRunning && w.clock==null && !w.Live && !w.Dirty,"disconnect stops clock");
                        Assert(Changes.Equal(demo.Data,File.ReadAllBytes(file)),"source file unchanged");
                        width=940;height=590;
                        w.Jump(Tab.Board);Image("SmallBoard");
                        w.Jump(Tab.Speed);Image("SmallSpeed");
                    }
                    finally
                    {
                        w.ReleaseClock();w.StopMonitor();w.EndDrawMonitor();
                        if(!p.HasExited)
                        {
                            p.StandardInput.WriteLine("exit");p.StandardInput.Close();
                            if(!p.WaitForExit(5000))throw new TimeoutException("Test child failed to exit");
                        }
                    }
                }
                Console.WriteLine("UI checks passed.");return 0;
            }
            catch(Exception ex){Console.WriteLine(ex);return 1;}
        }
    }
}
#endif