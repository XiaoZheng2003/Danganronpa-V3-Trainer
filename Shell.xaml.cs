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
        private enum Tab { People, Cards, Board, Dungeon, Materials, Gear, Link, Speed, Safety, Draws, Story, Gifts, Salmon }
        private static string[] names=>new[]{Locale.T("育成角色"),Locale.T("角色卡片"),Locale.T("本局育成"),Locale.T("绝望迷宫"),Locale.T("素材仓库"),Locale.T("装备仓库"),Locale.T("实时连接"),Locale.T("游戏倍速"),Locale.T("备份与恢复"),Locale.T("抽卡统计"),Locale.T("本篇与审判"),Locale.T("礼物背包"),Locale.T("红鲑鱼模式")};

        private Tab tab;
        private SlotFile selected;
        private readonly List<SlotFile> files=new List<SlotFile>();
        private EditSession session;
        private GameData D=>session?.Current;
        private GameLink connection;
        private bool Live=>connection!=null;
        private bool Ready=>D?.CanEdit==true;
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
            Languages.ItemsSource=Locale.Display;Languages.SelectedIndex=Locale.Index;
            Languages.SelectionChanged+=(s,e)=>
            {
                int index=Languages.SelectedIndex;
                if(index<0 || index==Locale.Index || updating)return;
                if(!Commit() || !Attempt(()=>Locale.Select(index,true)))
                {Languages.SelectedIndex=Locale.Index;return;}
                message="";Draw(true);
            };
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
                message=Locale.T("已取消当前页面尚未暂存的输入");Draw(true);e.Handled=true;return;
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
        private static string Detail(Exception e)=>string.IsNullOrEmpty(e.Message)?Locale.T("请重新载入数据后再试。"):e.Message;
        private bool Attempt(Action op)
        {
            try{op();return true;}
            catch(Exception e){Alert(Locale.T("操作未完成"),Detail(e));return false;}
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
            if(tab==Tab.Draws && drawViewPending)refreshDraws?.Invoke();
        }
        private Button Cancel(string title=null)=>ButtonFor(title??Locale.T("取消"),CloseModal);
        private Button Accept(string title,Action action,string variant="primary")=>ButtonFor(title,()=>{CloseModal();Attempt(action);},variant);
        private void Alert(string title,string text)
        {
            ModalWindow(title,"",Note(text,Ink,14),510,Cancel(Locale.T("知道了")));
        }
        private void DiscardThen(Action operation)
        {
            if(!Dirty){Attempt(operation);return;}
            ModalWindow(Locale.T("放弃尚未写入的修改？"),Locale.T("当前草稿还没有写入")+(Live?Locale.T("游戏内存。"):Locale.T("存档。")),
                Note(Live && stale?Locale.T("原队伍或场景已变化。继续将清除草稿，旧修改不会应用到新角色。"):
                    Locale.T("继续后会清除本次草稿与撤销历史。需要保留修改时，请先预览并写入")+(Live?"。":Locale.T("，或导出副本。"))),
                490,Cancel(Locale.T("返回编辑")),Accept(Locale.T("放弃草稿"),operation));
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
            Check(File.Exists(full)&&string.Equals(Path.GetExtension(full),".dat",StringComparison.OrdinalIgnoreCase),Locale.T("请打开或拖入一个 .dat 存档文件。"));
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
            StopMonitor();EndDrawMonitor();
            bindings.Clear();personAt=dungeonDetail=0;matId=gearId=0;cardFilter=matFilter=gearFilter=0;
            rosterQuery=cardQuery=matQuery=gearQuery="";message="";
        }
        private void OpenSlot(SlotFile item)
        {
            var source=item==null||item.Issue!=null?null:SaveFiles.Open(item.File);
            if(Live)ReleaseClock();
            ClearState();connection=null;selected=item;session=source==null?null:new EditSession(source);
            if(!Ready || tab==Tab.Link)tab=Tab.People;
            if(D?.HasStory==true && !D.Ready && (int)tab<6)tab=Tab.Story;
            else if(D?.HasStory==false && (tab==Tab.Story || tab==Tab.Gifts || tab==Tab.Salmon))tab=Tab.People;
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
            var dlg=new OpenFileDialog{Title=Locale.T("打开 V3 存档"),Filter=Locale.T("V3 存档 (*.dat)|*.dat"),CheckFileExists=true};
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
                System.Globalization.CultureInfo.InvariantCulture,out int v),field+Locale.T(" 需要填写整数。"));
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
                string action=label??Locale.T("调整")+names[(int)tab];
                bool applied=session.Apply(action,g=>
                {
                    foreach(var b in changed)b.Item2(g);
                    extra?.Invoke(g);
                });
                bindings.Clear();
                message=applied?Locale.T("已暂存 · ")+action:Locale.T("数值已符合目标");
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
            if(session?.CanUndo==true){var name=session.Last;session.Undo();message=Locale.T("已撤销 · ")+name;Draw(true);}
            else Draw(true);
        }
        private void Redo()
        {
            if(Pending || session?.CanRedo!=true)return;
            session.Redo();message=Locale.T("已重做 · ")+session.Last;Draw(true);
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
            bindings.Clear();mainScroll=null;refreshDraws=null;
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
                else if(tab==Tab.Draws)Body.Content=DrawsPage();
                else if(tab==Tab.Story || tab==Tab.Salmon || tab==Tab.Gifts)
                    Body.Content=D?.HasStory!=true?StoryMissing():tab==Tab.Story?StoryPage():tab==Tab.Gifts?GiftsPage():SalmonPage();
                else if(D?.Ready!=true)Body.Content=NoData();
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
            Brand.Text=Locale.T("育成工坊");
            Brand.FontSize=Locale.Index==2?19:21;
            StopSpeed.ToolTip=Locale.T("立即恢复原速，保留角色编辑草稿");
            StopSpeed.Content=Locale.T("恢复原速");
            FontFamily=new FontFamily(Locale.Index==2?"Segoe UI, Microsoft YaHei UI":Locale.Index==3?
                "Yu Gothic UI, Meiryo, Microsoft YaHei UI":Locale.Index==1?"Microsoft JhengHei UI, Microsoft YaHei UI":"Microsoft YaHei UI, Segoe UI");
            SideColumn.Width=new GridLength(Locale.Index==2?206:192);
            Sidebar.Children.Clear();
            foreach(var id in new[]{Tab.People,Tab.Cards,Tab.Board,Tab.Dungeon,Tab.Draws,Tab.Materials,Tab.Gear,
                Tab.Story,Tab.Gifts,Tab.Salmon,Tab.Link,Tab.Speed,Tab.Safety})
            {
                int i=(int)id;
                if(id==Tab.People || id==Tab.Dungeon || id==Tab.Story || id==Tab.Link)
                    Sidebar.Add(Txt(id==Tab.People?Locale.T("培育计划"):id==Tab.Dungeon?Locale.T("黑白熊的考验"):id==Tab.Story?Locale.T("才囚学园"):Locale.T("工具"),
                        11.5,"#9399B0",true).Gap(13,id==Tab.People?1:8,0,4));
                bool active=tab==id;
                string color=active?"White":"#C6CAD9";
                var row=Row(Navigation.Glyph(i,active).Gap(0,0,10),Txt(names[i],13.5,color,active));
                var b=ButtonFor(row,()=>Jump(id)).High(32).Gap(0,0,0,1);
                b.Background=Paint(active?"#35374B":"Transparent");b.BorderBrush=Brushes.Transparent;
                b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Padding=new Thickness(13,0,0,0);
                Sidebar.Add(b);
            }
            SourceTitle.Text=Live?Locale.T("实时数据"):Locale.T("当前存档");
            Slots.ItemsSource=null;Slots.IsEnabled=!Live && files.Count>0;
            if(Live)
            {
                Slots.ItemsSource=new[]{"Dangan3Win.exe   ·   PID "+connection.ProcessId+"   ·   "+connection.ReadAt.ToString("HH:mm:ss")+Locale.T(" 读取")};
                Slots.SelectedIndex=0;Slots.ToolTip=Locale.T("当前只编辑内存快照，不会自动写入存档。");
            }
            else if(files.Count>0){Slots.ItemsSource=files.ToArray();Slots.SelectedItem=selected;Slots.ToolTip=selected?.File;}
            else{Slots.ItemsSource=new[]{Locale.T("未找到存档，可手动打开或拖入文件")};Slots.SelectedIndex=0;Slots.ToolTip=null;}
            RefreshSpeedBadge();
            StatusText.Text=Live?Locale.T("实时模式  ·  测试版"):Ready?Locale.T("离线存档"):Locale.T("未载入数据");
            StatusHint.Text=Live?"PID "+connection.ProcessId+Locale.T("  /  按 F5 刷新"):selected==null?"Steam  /  Windows x64":Path.GetFileName(selected.File);
            StatusHint.ToolTip=Live?null:selected?.File;
            StatusLight.Fill=Paint(Live?"#55C4FF":Ready?"#56D9AE":"#EEB75B");
            SourceTools.Children.Clear();
            SourceTools.Add(ButtonFor(Locale.T("重新读取"),Reload,"",Locale.T("F5 · 刷新数据")));
            if(!Live)SourceTools.Add(ButtonFor(Locale.T("打开存档"),OpenDialog,"",Locale.T("Ctrl+O · 也可以直接拖入 .dat 文件")).Gap(8));
            SourceTools.Add(ButtonFor(Live?Locale.T("断开连接"):Locale.T("连接游戏"),Live?(Action)Disconnect:Connect,Live?"soft":"dark").Gap(8));
            undoButton=ButtonFor(Icon("\uE7A7",15,Ink),Undo,"",Locale.T("撤销上一步 · Ctrl+Z")).Wide(37);
            redoButton=ButtonFor(Icon("\uE7A6",15,Ink),Redo,"",Locale.T("重做 · Ctrl+Y")).Wide(37);
            undoButton.Padding=redoButton.Padding=new Thickness(0);
            resetButton=ButtonFor(Locale.T("重置"),()=>DiscardThen(()=>{session.Reset(session.Source);message=Locale.T("已丢弃全部草稿");Draw(true);}),"",Locale.T("丢弃当前的全部草稿"));
            reviewButton=ButtonFor(Live?Locale.T("预览并应用"):Locale.T("预览并写入"),Review,"primary",Locale.T("Ctrl+S · 写入前会再次确认"));
            exportButton=ButtonFor(Locale.T("导出副本"),Export,"",Locale.T("生成一个新的 .dat 文件，原存档保持不变"));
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
            string note=Live?Locale.T("应用后仅修改游戏内存，保存进度需在游戏内进行。"):
                D==null?Locale.T("支持 Steam 正式版的 SAVE-DATAxx.dat。"):
                dirty?Locale.T("写入前将自动备份原档。也可以直接导出独立副本。"):
                string.Join("   ·   ",new[]{selected?.Chapter,selected?.PlayTime}.Where(s=>!string.IsNullOrEmpty(s)));
            StatusMain.Text=draft?Locale.T("有未提交的输入  ·  回车暂存"):message!=""?message:dirty?Locale.T("有待写入的修改"):Live?Locale.T("已读取游戏快照，未写入"):Locale.T("尚未修改")+(D?.HasStory==true && (tab==Tab.Story || tab==Tab.Salmon || tab==Tab.Gifts || !D.Ready)?"   ·   "+Summary(D,true):Ready?"   ·   "+D.Graduates().Count()+Locale.T(" 名角色   /   ")+D.CardCount+Locale.T(" 张卡片"):"");
            if(stale && Live)
            {
                SourceTitle.Text=Locale.T("上次读取");
                MarkStaleView();
                StatusMain.Text=exited?Locale.T("原游戏已退出 · 已停止同步"):waiting?Locale.T("等待游戏数据 · 正在重试"):Locale.T("游戏数据已变化 · 已暂停写入");
                note=exited?Locale.T("新游戏读档后按 F5 重新连接。")+(dirty?Locale.T("草稿已保留。"):""):
                    dirty?Locale.T("保留原输入，不会应用到新队伍。确认后可用 F5 重新读取。"):
                    waiting?Locale.T("当前显示上次读取的结果。菜单稳定后将自动恢复。"):Locale.T("请按 F5 重新读取当前游戏。");
                StatusLight.Fill=Paint("#F1B75D");StatusHint.Text=waiting?Locale.T("正在重试 · 每 1.5 秒"):Locale.T("按 F5 重新读取");
                StatusHint.ToolTip=readProblem;
                StatusText.Text=waiting?Locale.T("等待实时数据"):Locale.T("实时数据已过期");
            }
            if(tab==Tab.Speed)
            {
                StatusMain.Text=clock?.IsRunning==true?Locale.T("正在加速 · 目标 ")+Rate(clock.Target):Locale.T("倍速独立于角色编辑草稿");
                note=clock?.IsRunning==true?Locale.T("切换页面或最小化后持续生效。断开连接、关闭工坊或点击恢复原速即可停止。"):Locale.T("游戏倍速不改动存档。选择倍率后点击「启用倍速」。");
            }
            StatusMain.Foreground=Paint(dirty||stale?Accent:message!=""?Green:Ink);
            StatusNote.Text=note;StatusNote.ToolTip=note;StatusMain.ToolTip=stale && Live?readProblem:StatusMain.Text;
            Title=(dirty?"*  ":"")+Locale.T("V3 育成工坊  1.6.0   ·   ")+(Live?Locale.T("实时模式"):selected==null?Locale.T("新枪弹辩驳 V3"):Path.GetFileName(selected.File));
        }
        private ScrollViewer Scroll(UIElement child)=>mainScroll=Pane(child);
        private UIElement NoData()
        {
            if(Live && D?.HasStory==true)
            {
                Subheading.Text=Locale.T("本篇与红鲑鱼");
                return Box(Col(Note(Locale.T("当前连接的是本篇或红鲑鱼。进入培育计划或绝望迷宫后，按 F5 读取对应数据。"),Ink,14).Wide(425).Centered(),
                    Row(ButtonFor(Locale.T("本篇与审判"),()=>Jump(Tab.Story)),ButtonFor(Locale.T("重新读取"),Reload,"primary").Gap(10)).Centered().Gap(0,20)).Centered(),22);
            }
            string title=selected==null?Locale.T("打开一份游戏存档"):selected.Issue!=null?Locale.T("无法识别该存档"):Locale.T("此槽还没有育成数据");
            string desc=selected==null?Locale.T("可以把 SAVE-DATAxx.dat 文件直接拖入此窗口，也可以连接正在运行的游戏。"):
                selected.Issue??Locale.T("选择上方标有「已育成」的槽位。若没有可用槽位，请在游戏中进入培育计划，保存一次后再重新读取。");
            Subheading.Text=selected?.File??Locale.T("支持 Steam 电脑版的正式版存档。");
            var panel=Col(Icon("\uE8E5",35,Accent).Centered(),Txt(title,21,Ink,true).Centered().Gap(0,15,0,9),
                Note(desc,Muted,14).Wide(435).Centered(),Row(ButtonFor(Locale.T("打开文件"),OpenDialog),ButtonFor(Locale.T("重新扫描"),()=>DiscardThen(()=>Rescan()),"primary").Gap(10)).Centered().Gap(0,22));
            return Box(panel.Centered(),22);
        }
    }
}