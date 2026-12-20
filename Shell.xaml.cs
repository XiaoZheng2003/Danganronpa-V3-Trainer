using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static V3Studio.UiKit;
using static V3Studio.GameData;

namespace V3Studio
{
    public partial class Shell : Window
    {
        private enum Tab { People, Cards, Board, Dungeon, Materials, Gear, Link, Speed, Safety }
        private readonly string[] names={"育成角色","角色卡片","本局育成","绝望迷宫","素材仓库","装备仓库","实时连接","游戏倍速","备份与恢复"};
        
        private Tab tab;
        private SlotFile selected;
        private readonly List<SlotFile> files=new List<SlotFile>();
        private EditSession session;
        private GameData D=>session?.Current;
        private GameLink connection;
        private bool Live=>connection!=null;
        private bool Ready=>D?.Ready==true;
        private bool updating,leaving;
        private int personAt,skillBuild,dungeonDetail;
        private string rosterQuery="",cardQuery="",matQuery="",gearQuery="";
        private int cardFilter,gearFilter,matFilter,matId,gearId;
        private ScrollViewer mainScroll;
        private Button undoButton,redoButton,reviewButton,exportButton,resetButton;
        private string message="";
        private readonly List<Tuple<Func<bool>,Action<GameData>>> bindings=new List<Tuple<Func<bool>,Action<GameData>>>();
        private bool Pending=>bindings.Any(x=>x.Item1());
        private bool Dirty=>Pending || session?.Dirty==true;
        private bool InOverlay=>Overlay.Visibility==Visibility.Visible;

        internal Shell(string path=null)
        {
            InitializeComponent();
            var area=SystemParameters.WorkArea;
            SourceInitialized+=(s,e)=>
            {
                if(PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11>=1.75 && SystemParameters.WorkArea.Height<740)
                    WindowState=WindowState.Maximized;
            };
            Width=Math.Max(MinWidth,Math.Min(Width,area.Width-24));Height=Math.Max(MinHeight,Math.Min(Height,area.Height-24));
            if(area.Width<MinWidth+10 || area.Height<MinHeight+10)
            {
                double scale=Math.Min(1,Math.Min((area.Width-18)/MinWidth,(area.Height-44)/MinHeight));
                CanvasRoot.LayoutTransform=new ScaleTransform(scale,scale);
                MinWidth=Math.Max(450,MinWidth*scale);MinHeight=Math.Max(330,MinHeight*scale);
                WindowState=WindowState.Maximized;
            }
            Slots.SelectionChanged+=(o,e)=>
            {
                if(updating || Live || !(Slots.SelectedItem is SlotFile next) || next==selected)return;
                updating=true;Slots.SelectedItem=selected;updating=false;
                DiscardThen(()=>OpenSlot(next));
            };
            Closing+=(o,e)=>
            {
                if(leaving || !Dirty)return;
                e.Cancel=true;
                DiscardThen(()=>{leaving=true;Dispatcher.BeginInvoke(new Action(Close));});
            };
            PreviewDragOver+=(o,e)=>
            {
                e.Effects=!InOverlay && e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
            };
            PreviewDrop+=(o,e)=>
            {
                e.Handled=true;
                if(!InOverlay && e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length==1)
                    DiscardThen(()=>OpenPath(paths[0]));
            };
            InitMonitor();InitSpeed();
            PreviewKeyDown+=OnKey;
            Rescan(path);
        }
        private void OnKey(object sender,KeyEventArgs e)
        {
            if(InOverlay)
            {
                if(e.Key==Key.Escape && !(Keyboard.FocusedElement is ComboBox c && c.IsDropDownOpen))
                {CloseModal();e.Handled=true;}
                return;
            }
            if(e.Key==Key.Escape && Pending && !(Keyboard.FocusedElement is ComboBox choice && choice.IsDropDownOpen))
            {
                message="已取消当前页面尚未暂存的输入";Draw(true);e.Handled=true;return;
            }
            if(Keyboard.Modifiers==ModifierKeys.Control)
            {
                if(e.Key==Key.O)OpenDialog();
                else if(e.Key==Key.S)Review();
                else if(e.Key==Key.Z && !(Keyboard.FocusedElement is TextBox))Undo();
                else if(e.Key==Key.Y && !(Keyboard.FocusedElement is TextBox))Redo();
                else return;
                e.Handled=true;
            }
            else if(e.Key==Key.F5)
            {
                if(tab==Tab.Speed){if(clock==null)BeginMeter();Draw(true);}
                else Reload();
                e.Handled=true;
            }
            else if(e.Key==Key.Enter && e.OriginalSource is TextBox && Pending)
            {if(Commit())Draw(true);e.Handled=true;}
        }
        private static string Detail(Exception e)=>string.IsNullOrEmpty(e.Message)?"请重新载入数据后再试。":e.Message;
        private bool Attempt(Action op)
        {
            try{op();return true;}
            catch(Exception e){Alert("操作未完成",Detail(e));return false;}
        }
        private void ModalWindow(string title,string note,UIElement content,double width,params Button[] actions)
        {
            CanvasRoot.Children[0].IsEnabled=false;CanvasRoot.Children[1].IsEnabled=false;
            Modal.Width=width;
            ModalTitle.Text=title;ModalNote.Text=note;
            ModalContent.Content=content;ModalButtons.Children.Clear();
            foreach(var action in actions)ModalButtons.Add(action.Gap(9));
            Overlay.Visibility=Visibility.Visible;
            if(actions.Length>0)actions[0].Focus();
        }
        private void CloseModal()
        {
            pendingResume=null;
            Overlay.Visibility=Visibility.Collapsed;ModalContent.Content=null;ModalButtons.Children.Clear();
            CanvasRoot.Children[0].IsEnabled=true;CanvasRoot.Children[1].IsEnabled=true;
        }
        private Button Cancel(string title="取消")=>ButtonFor(title,CloseModal);
        private Button Accept(string title,Action action,string variant="primary")=>ButtonFor(title,()=>{CloseModal();Attempt(action);},variant);
        private void Alert(string title,string text)
        {
            ModalWindow(title,"",Note(text,Ink,14),510,Cancel("知道了"));
        }
        private void DiscardThen(Action operation)
        {
            if(!Dirty){Attempt(operation);return;}
            ModalWindow("放弃尚未写入的修改？","当前草稿还没有写入"+(Live?"游戏内存。":"存档。"),
                Note(Live && stale?"原队伍或场景已变化。继续将清除草稿，旧修改不会应用到新角色。":
                    "继续后会清除本次草稿与撤销历史。需要保留修改时，请先预览并写入"+(Live?"。":"，或导出副本。")),
                490,Cancel("返回编辑"),Accept("放弃草稿",operation));
        }
        private void Rescan(string path=null)
        {
            files.Clear();files.AddRange(SaveFiles.Discover());
            if(path!=null && File.Exists(path)){OpenPath(path);return;}
            OpenSlot(files.FirstOrDefault());
        }
        private void OpenPath(string path)
        {
            string full=Path.GetFullPath(path);
            Check(File.Exists(full)&&string.Equals(Path.GetExtension(full),".dat",StringComparison.OrdinalIgnoreCase),"请打开或拖入一个 .dat 存档文件。");
            var item=SlotFile.Read(full);
            ReplaceSlot(item);OpenSlot(item);
        }
        private void ReplaceSlot(SlotFile item)
        {
            int at=files.FindIndex(s=>string.Equals(s.File,item.File,StringComparison.OrdinalIgnoreCase));
            if(at<0)files.Insert(0,item);else files[at]=item;
        }
        private void ClearState()
        {
            StopMonitor();
            bindings.Clear();personAt=dungeonDetail=0;matId=gearId=0;cardFilter=matFilter=gearFilter=0;
            rosterQuery=cardQuery=matQuery=gearQuery="";message="";
        }
        private void OpenSlot(SlotFile item)
        {
            var source=item==null||item.Issue!=null?null:SaveFiles.Open(item.File);
            if(Live)ReleaseClock();
            ClearState();connection=null;selected=item;session=source==null?null:new EditSession(source);
            if(!Ready || tab==Tab.Link)tab=Tab.People;
            Draw();
        }
        private void Reload()=>DiscardThen(()=>
        {
            Tab previous=tab;
            if(Live)
            {
                ReloadLive();
            }
            else
            {
                string old=selected?.File;
                Rescan(old);
                if(Ready && tab!=previous){tab=previous;Draw();}
            }
        });
        private void OpenDialog()
        {
            var dlg=new OpenFileDialog{Title="打开 V3 存档",Filter="V3 存档 (*.dat)|*.dat",CheckFileExists=true};
            if(dlg.ShowDialog(this)==true)DiscardThen(()=>OpenPath(dlg.FileName));
        }

        private void Watch(Func<bool> has,Action<GameData> apply,params Control[] controls)
        {
            bindings.Add(Tuple.Create(has,apply));
            foreach(var ctl in controls)
            {
                if(ctl is TextBox input)input.TextChanged+=(s,e)=>UpdateFooter();
                if(ctl is ComboBox choice)choice.SelectionChanged+=(s,e)=>UpdateFooter();
            }
        }
        private static int Number(TextBox box,string field,int low,int high)
        {
            Check(int.TryParse(box.Text.Trim(),System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,out int v),field+" 需要填写整数。");
            return Range(v,low,high,field);
        }
        private TextBox Numeric(string label,int original,int min,int max,Action<GameData,int> save)
        {
            var initial=original.ToString();
            var box=Edit(initial,label+"  ·  "+min+" – "+max,true);
            Watch(()=>box.Text.Trim()!=initial,g=>save(g,Number(box,label,min,max)),box);
            return box;
        }
        private bool Commit(string label=null,Action<GameData> extra=null)
        {
            if(!Ready)return extra==null;
            var changed=bindings.Where(x=>x.Item1()).ToArray();
            if(changed.Length==0 && extra==null)return true;
            return Attempt(()=>
            {
                string action=label??"调整"+names[(int)tab];
                bool applied=session.Apply(action,g=>
                {
                    foreach(var b in changed)b.Item2(g);
                    extra?.Invoke(g);
                });
                bindings.Clear();
                message=applied?"已暂存 · "+action:"数值已符合目标";
            });
        }
        private void Modify(string label,Action<GameData> change)
        {
            if(Commit(label,change))Draw(true);
        }
        private Button Quick(string title,string label,Action<GameData> change,string variant="",string hint=null)
            =>ButtonFor(title,()=>Modify(label,change),variant,hint);
        private void Undo()
        {
            if(Pending)
            {
                if(!Commit())return;
            }
            if(session?.CanUndo==true){var name=session.Last;session.Undo();message="已撤销 · "+name;Draw(true);}
            else Draw(true);
        }
        private void Redo()
        {
            if(Pending || session?.CanRedo!=true)return;
            session.Redo();message="已重做 · "+session.Last;Draw(true);
        }
        private void Jump(Tab target,int character=0)
        {
            if(!Commit())return;
            if(character!=0){personAt=character;rosterQuery="";}
            dungeonDetail=0;tab=target;message="";Draw();
        }
        private void Draw(bool keep=false)
        {
            double scroll=keep && mainScroll!=null ?mainScroll.VerticalOffset:0;
            bindings.Clear();mainScroll=null;
            updating=true;
            try
            {
                ResetSpeedView();RenderShell();
                HeadActions.Children.Clear();
                Actions.Visibility=tab==Tab.Speed?Visibility.Collapsed:Visibility.Visible;monitorLine=null;revertButton=null;liveBadge=null;
                Heading.Text=names[(int)tab];Subheading.Text="";
                if(tab==Tab.Link)Body.Content=LinkPage();
                else if(tab==Tab.Safety)Body.Content=BackupPage();
                else if(tab==Tab.Speed)Body.Content=SpeedPage();
                else if(!Ready)Body.Content=NoData();
                else switch(tab)
                {
                    case Tab.People:Body.Content=PeoplePage();break;
                    case Tab.Cards:Body.Content=CardPage();break;
                    case Tab.Board:Body.Content=BoardPage();break;
                    case Tab.Dungeon:Body.Content=DungeonPage();break;
                    case Tab.Materials:Body.Content=ItemPage(true);break;
                    case Tab.Gear:Body.Content=ItemPage(false);break;
                }
            }
            finally{updating=false;}
            UpdateFooter();
            if(scroll>0 && mainScroll!=null)mainScroll.ScrollToVerticalOffset(scroll);
        }
        private void RenderShell()
        {
            Sidebar.Children.Clear();
            for(int i=0;i<names.Length;i++)
            {
                if(i==0||i==3||i==6)
                    Sidebar.Add(Txt(i==0?"培育计划":i==3?"黑白熊的考验":"工具",11.5,"#9399B0",true).Gap(13,i==0?1:14,0,6));
                var id=(Tab)i;
                bool active=tab==id;
                string color=active?"White":"#C6CAD9";
                var row=Row(Navigation.Glyph(i,active).Gap(0,0,10),Txt(names[i],14,color,active));
                var b=ButtonFor(row,()=>Jump(id)).High(35).Gap(0,0,0,1);
                b.Background=Paint(active?"#35374B":"Transparent");b.BorderBrush=Brushes.Transparent;
                b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Padding=new Thickness(13,0,0,0);
                Sidebar.Add(b);
            }
            SourceTitle.Text=Live?"实时数据":"当前存档";
            Slots.ItemsSource=null;Slots.IsEnabled=!Live && files.Count>0;
            if(Live)
            {
                Slots.ItemsSource=new[]{"Dangan3Win.exe   ·   PID "+connection.ProcessId+"   ·   "+connection.ReadAt.ToString("HH:mm:ss")+" 读取"};
                Slots.SelectedIndex=0;Slots.ToolTip="当前只编辑内存快照，不会自动写入存档。";
            }
            else if(files.Count>0){Slots.ItemsSource=files.ToArray();Slots.SelectedItem=selected;Slots.ToolTip=selected?.File;}
            else{Slots.ItemsSource=new[]{"未找到存档，可手动打开或拖入文件"};Slots.SelectedIndex=0;Slots.ToolTip=null;}
            RefreshSpeedBadge();
            StatusText.Text=Live?"实时模式  ·  测试版":Ready?"离线存档":"未载入数据";
            StatusHint.Text=Live?"PID "+connection.ProcessId+"  /  按 F5 刷新":selected==null?"Steam  /  Windows x64":Path.GetFileName(selected.File);
            StatusHint.ToolTip=Live?null:selected?.File;
            StatusLight.Fill=Paint(Live?"#55C4FF":Ready?"#56D9AE":"#EEB75B");
            SourceTools.Children.Clear();
            SourceTools.Add(ButtonFor("重新读取",Reload,"","F5 · 刷新数据"));
            if(!Live)SourceTools.Add(ButtonFor("打开存档",OpenDialog,"","Ctrl+O · 也可以直接拖入 .dat 文件").Gap(8));
            SourceTools.Add(ButtonFor(Live?"断开连接":"连接游戏",Live?(Action)Disconnect:Connect,Live?"soft":"dark").Gap(8));
            undoButton=ButtonFor(Icon("\uE7A7",15,Ink),Undo,"","撤销上一步 · Ctrl+Z").Wide(37);
            redoButton=ButtonFor(Icon("\uE7A6",15,Ink),Redo,"","重做 · Ctrl+Y").Wide(37);
            undoButton.Padding=redoButton.Padding=new Thickness(0);
            resetButton=ButtonFor("重置",()=>DiscardThen(()=>{session.Reset(session.Source);message="已丢弃全部草稿";Draw(true);}),"","丢弃当前的全部草稿");
            reviewButton=ButtonFor(Live?"预览并应用":"预览并写入",Review,"primary","Ctrl+S · 写入前会再次确认");
            exportButton=ButtonFor("导出副本",Export,"","生成一个新的 .dat 文件，原存档保持不变");
            Actions.Children.Clear();
            Actions.Visibility=tab==Tab.Speed?Visibility.Collapsed:Visibility.Visible;
            Actions.Add(undoButton,redoButton.Gap(6),resetButton.Gap(8));
            if(!Live)Actions.Add(exportButton.Gap(8));
            Actions.Add(reviewButton.Gap(8));
        }
        private void UpdateFooter()
        {
            if(updating || reviewButton==null)return;
            bool draft=Pending;
            bool dirty=draft || session?.Dirty==true;
            reviewButton.IsEnabled=dirty && !stale;undoButton.IsEnabled=draft || session?.CanUndo==true;
            redoButton.IsEnabled=!draft && session?.CanRedo==true;resetButton.IsEnabled=dirty;
            exportButton.IsEnabled=D!=null && !Live;
            string note=Live?"应用后仅修改游戏内存，保存进度需在游戏内进行。":
                D==null?"支持 Steam 正式版的 SAVE-DATAxx.dat。":
                dirty?"写入前将自动备份原档。也可以直接导出独立副本。":
                string.Join("   ·   ",new[]{selected?.Chapter,selected?.PlayTime}.Where(s=>!string.IsNullOrEmpty(s)));
            StatusMain.Text=draft?"有未提交的输入  ·  回车暂存":message!=""?message:dirty?"有待写入的修改":Live?"已读取游戏快照，未写入":"尚未修改"+(Ready?"   ·   "+D.Graduates().Count()+" 名角色   /   "+D.CardCount+" 张卡片":"");
            if(stale && Live)
            {
                SourceTitle.Text="上次读取";
                MarkStaleView();
                StatusMain.Text=exited?"原游戏已退出 · 已停止同步":waiting?"等待游戏数据 · 正在重试":"游戏数据已变化 · 已暂停写入";
                note=exited?"新游戏读档后按 F5 重新连接。"+(dirty?"草稿已保留。":""):
                    dirty?"保留原输入，不会应用到新队伍。确认后可用 F5 重新读取。":
                    waiting?"当前显示上次读取的结果。菜单稳定后将自动恢复。":"请按 F5 重新读取当前游戏。";
                StatusLight.Fill=Paint("#F1B75D");StatusHint.Text=waiting?"正在重试 · 每 1.5 秒":"按 F5 重新读取";
                StatusHint.ToolTip=readProblem;
                StatusText.Text=waiting?"等待实时数据":"实时数据已过期";
            }
            if(tab==Tab.Speed)
            {
                StatusMain.Text=clock?.IsRunning==true?"正在加速 · 目标 "+Rate(clock.Target):"倍速独立于角色编辑草稿";
                note=clock?.IsRunning==true?"切换页面或最小化后持续生效。断开连接、关闭工坊或点击恢复原速即可停止。":"游戏倍速不改动存档。选择倍率后点击「启用倍速」。";
            }
            StatusMain.Foreground=Paint(dirty||stale?Accent:message!=""?Green:Ink);
            StatusNote.Text=note;StatusNote.ToolTip=note;StatusMain.ToolTip=stale && Live?readProblem:StatusMain.Text;
            Title=(dirty?"*  ":"")+"V3 育成工坊  1.4   ·   "+(Live?"实时模式":selected==null?"新枪弹辩驳 V3":Path.GetFileName(selected.File));
        }
        private ScrollViewer Scroll(UIElement child)=>mainScroll=Pane(child);
        private UIElement NoData()
        {
            string title=selected==null?"打开一份游戏存档":selected.Issue!=null?"无法识别该存档":"此槽还没有育成数据";
            string desc=selected==null?"可以把 SAVE-DATAxx.dat 文件直接拖入此窗口，也可以连接正在运行的游戏。":
                selected.Issue??"选择上方标有「已育成」的槽位。若没有可用槽位，请在游戏中进入培育计划，保存一次后再重新读取。";
            Subheading.Text=selected?.File??"支持 Steam 电脑版的正式版存档。";
            var panel=Col(Icon("\uE8E5",35,Accent).Centered(),Txt(title,21,Ink,true).Centered().Gap(0,15,0,9),
                Note(desc,Muted,14).Wide(435).Centered(),Row(ButtonFor("打开文件",OpenDialog),ButtonFor("重新扫描",()=>Rescan(),"primary").Gap(10)).Centered().Gap(0,22));
            return Box(panel.Centered(),22);
        }
    }
}