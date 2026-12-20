using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;
using static V3Studio.UiKit;

namespace V3Studio
{
    public partial class Shell
    {
        private readonly DispatcherTimer monitor=new DispatcherTimer(DispatcherPriority.Background);
        private TextBlock monitorLine;
        private Button revertButton;
        private Border liveBadge;
        private Border ReadingBadge(string label)
        {
            liveBadge=Badge(label);
            return liveBadge;
        }
        private void MarkStaleView()
        {
            if(liveBadge!=null)
            {
                liveBadge.Background=Paint("#FFF1D4");
                liveBadge.Child=Txt(waiting?Locale.T("正在重试"):Locale.T("上次读取"),11.5,"#855514",true).Centered();
                liveBadge.ToolTip=readProblem;
            }
            if(tab==Tab.Dungeon || tab==Tab.Board || tab==Tab.Draws || tab==Tab.Story || tab==Tab.Salmon)
                Subheading.Text=Locale.T("上次读取  ·  ")+connection.ReadAt.ToString("HH:mm:ss")+
                    (waiting?Locale.T("  /  正在等待游戏数据"):Locale.T("  /  数据已过期，暂停应用"));
        }
        private bool observing,stale,waiting,exited;
        private string readProblem="";
        private int epoch;
        private void InitMonitor()
        {
            monitor.Interval=TimeSpan.FromSeconds(1.5);
            monitor.Tick+=OnMonitor;
            InitDrawMonitor();
            Closed+=(s,e)=>{StopMonitor();EndDrawMonitor();};
        }
        private void StopMonitor()
        {
            monitor.Stop();epoch++;stale=waiting=exited=false;monitorLine=null;readProblem="";
        }
        private void StartMonitor()
        {
            StopMonitor();
            if(Live){monitor.Start();StartDrawMonitor();}
        }
        private void LockSnapshot(string reason,bool retry,bool gameEnded=false)
        {
            stale=true;exited=gameEnded;waiting=retry && !gameEnded && !Dirty;
            readProblem=reason;
            if(waiting)monitor.Start();else monitor.Stop();
            if(revertButton!=null)revertButton.IsEnabled=false;
            if(monitorLine!=null)
            {
                monitorLine.Foreground=Paint(Accent);
                monitorLine.Text=reason;
            }
            UpdateFooter();
            if(gameEnded)RefreshDrawDetails();
        }
        private void ReadFailure(Exception error)
        {
            bool ended=!connection.GameStillRunning();
            if(ended){ReleaseClock();EndDrawMonitor();}
            LockSnapshot(ended?Locale.T("原游戏已退出。新游戏读档后按 F5 重新连接。"):Detail(error),true,ended);
        }
        private static string ReadingSummary(GameData state)
        {
            if(state.InGacha)return Locale.T("抽卡 · ")+state.N(GameData.Gold).ToString("N0")+" G";
            if(state.HasStory && !state.Ready)return Summary(state);
            if(state.HasBoard)return Locale.T("当前棋盘 · ")+Catalog.Name(state.N(GameData.Student));
            if(state.InDungeon)return Locale.T("实时出战队伍 · ")+state.N(GameData.Gold).ToString("N0")+" G";
            return Locale.T("共用数据 · 未检测到出战队伍");
        }
        private void AdoptReading(GameLink.Reading next,bool automatic)
        {
            var state=next.Data;
            bool newLink=connection!=next.Link;
            bool newDraw=!session.Source.InGacha && state.InGacha;
            bool newStory=!session.Source.HasStory && state.HasStory;
            bool fromStory=session.Source.HasStory && !state.HasStory;
            bool newBoard=!session.Source.HasBoard && state.HasBoard;
            bool newParty=!session.Source.InDungeon && state.InDungeon;
            // A drill-down follows the chosen identity, never a replacement in the same position.
            bool leftMember=dungeonDetail!=0 && (newLink || session.Source.Dungeon?.SameMember(state.Dungeon,dungeonDetail)!=true);
            if(leftMember)dungeonDetail=0;
            if(!GameLink.Equivalent(session.Source,state))next.Link.ForgetRevert();
            connection=next.Link;connection.MarkRead();
            bindings.Clear();session=new EditSession(state);StartMonitor();
            if(newDraw && (tab==Tab.Dungeon || tab==Tab.Board || tab==Tab.Cards || tab==Tab.Story))tab=Tab.Draws;
            else if(newStory && (int)tab<6)tab=Tab.Story;
            else if(fromStory && (tab==Tab.Story || tab==Tab.Salmon || tab==Tab.Gifts))tab=state.HasBoard?Tab.Board:Tab.Dungeon;
            else if(newBoard && tab==Tab.Dungeon)tab=Tab.Board;
            else if(newParty && tab==Tab.Board)tab=Tab.Dungeon;
            message=(newLink?Locale.T("已重新连接 · "):automatic?Locale.T("已同步 · "):Locale.T("已读取 · "))+ReadingSummary(state);
            Draw(!leftMember && !newLink && !newParty && !newBoard && !newDraw && !newStory);
        }
        private void ReloadLive()
        {
            // Invalidate any in-flight poll before replacing the session.
            epoch++;
            GameLink.Reading next;
            try
            {
                if(!connection.GameStillRunning())
                {
                    ReleaseClock();
                    var fresh=GameLink.Connect();
                    next=new GameLink.Reading(fresh,fresh.Snapshot());
                }
                else next=connection.ReadLatest(stale);
            }
            catch(Exception error)
            {
                ReadFailure(error);
                if(exited)
                {
                    readProblem=Detail(error);
                    if(monitorLine!=null)monitorLine.Text=readProblem;
                }
                UpdateFooter();
                return;
            }
            AdoptReading(next,false);
        }
        private void ObserveReading(int version,GameLink link,GameLink.Reading next,Exception error)
        {
            if(version!=epoch || connection!=link || InOverlay || session==null)return;
            if(error!=null){ReadFailure(error);return;}
            if(stale || !GameLink.Equivalent(session.Source,next.Data))
            {
                if(Dirty)
                {
                    LockSnapshot(Locale.T("游戏数据已变化。保留的草稿未应用，请核对后按 F5。"),false);
                    return;
                }
                AdoptReading(next,true);
            }
            else if(monitorLine!=null)
                monitorLine.Text=DateTime.Now.ToString("HH:mm:ss")+Locale.T("  ·  当前数据一致，正在自动核对。");
        }
        private async void OnMonitor(object sender,EventArgs e)
        {
            if(observing || !Live || InOverlay || (stale && !waiting) || WindowState==WindowState.Minimized || !IsVisible)return;
            int version=epoch;var link=connection;bool renew=stale;
            GameLink.Reading current=null;Exception error=null;
            observing=true;
            try{current=await Task.Run(()=>link.ReadLatest(renew));}
            catch(Exception problem){error=problem;}
            finally{observing=false;}
            ObserveReading(version,link,current,error);
        }
    }
}
