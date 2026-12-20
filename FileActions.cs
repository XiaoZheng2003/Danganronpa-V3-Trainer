using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using static V3Studio.GameData;
using static V3Studio.UiKit;

namespace V3Studio
{
    public partial class Shell
    {
        private static string Summary(GameData g,bool preferStory=false)
        {
            if(g.HasStory && (preferStory || !g.Ready))return Locale.T("本篇")+"   ·   Lv."+g.H(StoryLevel)+"   ·   "+g.H(Mono)+Locale.T(" 黑白熊徽章")+"   ·   "+g.N(Casino).ToString("N0")+Locale.T(" 赌场代币");
            if(!g.Ready)return Locale.T("尚无育成数据");
            return g.Graduates().Count()+Locale.T(" 名角色  ·  ")+g.CardCount+Locale.T(" 张卡  ·  ")+g.N(Gold).ToString("N0")+" G  ·  "+g.N(FloorRecord)+" F";
        }
        private static bool SamePath(string a,string b)=>string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);
        private void Export()
        {
            if(Live || session==null || !Commit())return;
            Draw(true);
            var dialog=new SaveFileDialog
            {
                Title=Locale.T("导出至 Steam 存档目录以外的新文件"),
                Filter=Locale.T("游戏存档 (*.dat)|*.dat"),DefaultExt=".dat",AddExtension=true,
                FileName=Path.GetFileNameWithoutExtension(selected.File)+Locale.T("-副本-")+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".dat",
                OverwritePrompt=false,InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };
            if(dialog.ShowDialog(this)!=true)return;
            Attempt(()=>
            {
                SaveFiles.Export(dialog.FileName,D);
                message=Locale.T("已导出副本，原文件未变更");UpdateFooter();
                ModalWindow(Locale.T("副本已导出"),Locale.T("编辑草稿仍保留在当前窗口。原存档未被覆盖。"),
                    Note(dialog.FileName,Ink,14),550,Cancel(Locale.T("返回编辑")),Accept(Locale.T("打开副本"),()=>OpenPath(dialog.FileName),"dark"));
            });
        }
        private static Grid ReviewLine(string field,string group,string before,string after,bool title)
        {
            TextBlock Label(string value,string tone)
            {
                var t=Txt(value,title?12.5:13,title?Muted:tone,title||tone==Green);
                t.ToolTip=value;
                if(!title){t.TextWrapping=TextWrapping.Wrap;t.TextTrimming=TextTrimming.None;}
                return t.Gap(0,0,10);
            }
            return GridCols(new double[]{-1.15,-1,-1.05,24,-1.05},
                Label(group,Ink),Label(field,Muted),Label(before,Ink),title?null:Icon("\uE72A",11,Muted),Label(after,Green));
        }
        private FrameworkElement Comparison(List<ReviewRow> all,UIElement footer)
        {
            var search=Edit("",Locale.T("筛选修改预览"));
            var rows=Col();
            var pane=Pane(rows);pane.MaxHeight=330;
            var counter=Txt("",12,Muted,true);
            int limit=80;
            void Populate()
            {
                rows.Children.Clear();
                var query=search.Text.Trim();
                var filtered=all.Where(x=>Matches(query,x.Group,x.Detail,x.Before,x.After)).ToList();
                counter.Text=filtered.Count+" / "+all.Count+Locale.T(" 项");
                foreach(var v in filtered.Take(limit))rows.Add(ReviewLine(v.Detail,v.Group,v.Before,v.After,false),Rule(8));
                if(limit<filtered.Count)
                    rows.Add(ButtonFor(Locale.T("显示更多  ·  还有 ")+(filtered.Count-limit)+Locale.T(" 项"),()=>{limit+=80;Populate();},"link"));
                if(filtered.Count==0)rows.Add(Note(Locale.T("没有匹配项。")));
            }
            search.TextChanged+=(s,e)=>{limit=80;Populate();pane.ScrollToHome();};
            Populate();
            var toolbar=Pair(SearchField(search,Locale.T("搜索角色、字段或物品")).Gap(0,0,12),counter);
            var header=Col(toolbar,Box(ReviewLine(Locale.T("项目"),Locale.T("对象"),Locale.T("修改前"),Locale.T("修改后"),true),9,Soft,6,"Transparent").Gap(0,10,0,9));
            // Only the comparison itself scrolls, even if the user resizes an open preview.
            return Rows(header,pane.Gap(9,2,0,0),footer);
        }
        private void Review()
        {
            if(Live && stale){Alert(Locale.T("请先重新读取"),Locale.T("游戏数据已变化或当前连接失效。确认游戏停在静止菜单后再按 F5。"));return;}
            if(!Ready || !Commit())return;
            Draw(true);
            if(!session.Dirty){message=Locale.T("当前内容没有变化");UpdateFooter();return;}
            Attempt(()=>
            {
                var original=session.Source;var edited=session.Current;
                var report=Changes.Report(original,edited);
                var fields=Changes.Fields(original,edited);
                int count=fields.Count;
                var changedCards=fields.Where(f=>f.Offset>=Hand && f.Offset<(Live?LiveHandEnd:HandEnd))
                    .Select(f=>((f.Offset-Hand)/4)%HandSlots).Distinct().ToArray();
                bool locked=!Live && SaveFiles.Running();
                string target=Live?"Dangan3Win.exe  ·  PID "+connection.ProcessId:selected.File;
                bool cashEdit=D.InGacha && fields.Any(f=>f.Offset==Gold || f.Offset==LiveWallet || f.Offset==LiveDisplay);
                var warning=Live?Info((cashEdit?Locale.T("请停在抽卡次数选择菜单，等待三处余额同步。"):
                    D.HasStory?Locale.T("请停在手册菜单，避免对话、结算或保存中应用。"):D.HasBoard?Locale.T("当前棋盘 · ")+Catalog.Name(D.N(Student))+"  "+Changes.Month(session.Source.BoardTurn)+"。":
                    D.InDungeon?Locale.T("「队员」只改出战记录，「毕业」只改角色库。"):"")+(changedCards.Length>0?
                    Locale.T("请先关闭游戏的「卡片」列表，停在掷骰菜单。"):Locale.T("请停在静止菜单。"))+SpeedNotice()+Locale.T("遇到异常请退出且不要保存。"),true):
                    locked?Info(Locale.T("游戏正在运行，暂时不能写回原档。可以导出副本，或退出游戏并等待 Steam 同步后重新预览。"),true):
                    Info(Locale.T("会先备份并核对当前文件，写入后再次校验。请等 Steam 云同步完成。新增记录、换装和本局育成属于实验功能。"),true);
                var resume=Live?ResumeChoice():null;
                var content=Comparison(report,Col(warning.Gap(0,11),resume?.Gap(1,12)));
                var confirm=Accept(Live?Locale.T("确认应用到游戏"):Locale.T("备份并写入"),()=>
                {
                    Check(session.Source==original && session.Current==edited,Locale.T("预览期间草稿发生变化，请重新核对。"));
                    if(Live)
                    {
                        string details=Locale.T("已核对 ")+count+Locale.T(" 个字段。请重新打开游戏中的对应菜单检查变化。");
                        if(cashEdit)details=Locale.T("已核对抽卡可用余额、钱包和界面显示，三处均为 ")+edited.N(Gold).ToString("N0")+" G。";
                        if(changedCards.Length>0)
                        {
                            string names=string.Join("、",changedCards.Select(i=>Catalog.BoardCards[edited.HandId(i)]));
                            details=Locale.T("已回读核对 ")+changedCards.Length+Locale.T(" 张手牌的编号和效果（")+names+Locale.T("）。请在游戏中重新打开「卡片」查看。");
                            if(changedCards.Any(i=>edited.HandId(i)==8 || edited.HandId(i)==14))
                                details+=Locale.T("「希望」遇到绝望格时自动触发，「成功」在手术时自动触发。");
                        }
                        CompleteLiveEdit(()=>connection.Apply(original,edited),resume,Locale.T("已写入游戏内存并回读核对"),
                            details+Locale.T("需要保留时再在游戏中保存。当前连接内可在「实时连接」回退上一次写入。"));
                    }
                    else
                    {
                        string path=selected.File;
                        string backup=SaveFiles.Write(path,original,edited);
                        RefreshFile(path,Locale.T("存档已写入并校验"));
                        ModalWindow(Locale.T("已写入 ")+Path.GetFileName(path),Locale.T("原文件已自动备份，可以从「备份与恢复」回退。"),
                            Col(Subtitle(Locale.T("写入后")).Gap(0,0,0,6),Note(Summary(D),Green,14),Rule(),Note(Locale.T("备份目录")),Note(Path.GetDirectoryName(backup),Ink)),580,
                            Cancel(Locale.T("完成")),Accept(Locale.T("查看备份"),()=>Jump(Tab.Safety),"dark"));
                    }
                });
                confirm.IsEnabled=!locked;
                var buttons=new List<Button>{Cancel(Locale.T("返回编辑"))};
                if(!Live)buttons.Add(Accept(Locale.T("导出副本"),Export,""));
                buttons.Add(confirm);
                ModalWindow(Live?Locale.T("核对实时修改"):Locale.T("核对存档修改"),target+"\n"+report.Count+Locale.T(" 项改动   ·   ")+count+Locale.T(" 个数据字段   ·   筛选仅影响预览，确认会应用全部改动"),content,828,buttons.ToArray());
            });
        }
        private void RefreshFile(string path,string text)
        {
            var item=SlotFile.Read(path);ReplaceSlot(item);selected=item;
            bindings.Clear();session=new EditSession(SaveFiles.Open(path));message=text;Draw(true);
        }
        private void Connect()
        {
            if(Live)return;
            DiscardThen(()=>
            {
                var link=GameLink.Connect();
                var state=link.Snapshot();
                if(clock!=null && !clock.Matches(link))ReleaseClock();
                if(clock==null)clockError="";
                ClearState();connection=link;session=new EditSession(state);StartMonitor();
                if(tab!=Tab.Speed && tab!=Tab.Draws)
                    tab=state.InGacha?Tab.Draws:state.HasBoard?Tab.Board:state.HasStory && !state.Ready?
                        (tab==Tab.Gifts || tab==Tab.Salmon?tab:Tab.Story):Tab.Dungeon;
                message=Locale.T("已读取 · ")+ReadingSummary(state);Draw();
            });
        }
        private void Disconnect()
        {
            DiscardThen(()=>
            {
                string previous=selected?.File;
                ReleaseClock();connection=null;session=null;ClearState();
                tab=Tab.People;Rescan(previous);
                message=Locale.T("已断开连接，返回离线存档");UpdateFooter();
            });
        }
        private void RevertLive()
        {
            if(!Live || stale || !connection.CanRevert)return;
            DiscardThen(()=>
            {
                var rows=connection.RevertPreview();
                var resume=ResumeChoice();
                var content=Comparison(rows,resume?.Gap(1,12));
                ModalWindow(Locale.T("回退上次实时写入"),SpeedNotice()+Locale.T("若游戏数据已变化，回退会自动中止。回退不影响已保存的文件。"),
                    content,810,Cancel(),Accept(Locale.T("确认回退"),()=>CompleteLiveEdit(connection.Revert,resume,Locale.T("已撤回上次实时写入"))));
            });
        }
        private UIElement LinkPage()
        {
            Subheading.Text=Locale.T("Windows x64   /   Steam 版本 2186010   ·   实时写入为实验功能");
            HeadActions.Add(ButtonFor(Locale.T("游戏倍速"),()=>Jump(Tab.Speed),"dark").Gap(0,0,8));
            if(Live && !stale && connection.CanRevert)
            {
                revertButton=ButtonFor(Locale.T("回退上次实时写入"),RevertLive,"soft");
                HeadActions.Add(revertButton);
            }
            var action=Live?ButtonFor(Locale.T("重新读取"),Reload,"primary"):ButtonFor(Locale.T("连接并读取"),Connect,"primary");
            var meta=Live?Summary(D):Locale.T("读档后可连接本篇、红鲑鱼、培育计划、绝望迷宫或抽卡菜单。");
            monitorLine=Live?Note(stale?readProblem:ReadingSummary(D)+Locale.T("。窗口可见时每 1.5 秒核对一次。"),stale?Accent:Green):null;
            var header=Box(Pair(Col(Row(Icon("\uE968",20,Live?Green:Accent).Gap(0,0,10),Subtitle(Live?Locale.T("已连接 Dangan3Win.exe"):Locale.T("未连接游戏"))),
                Note(meta,Muted,13).Gap(0,9),monitorLine?.Gap(0,6)),action.Gap(12)),20);
            var warning=Info(Locale.T("停在静止菜单再应用。过场或换队时会自动重新读取，有草稿时会暂停写入。游戏重启后按 F5 重新连接。"),true);
            FrameworkElement Step(int number,string headline,string body)=>Pair(Chip("0"+number,Pale,Accent).Gap(0,0,14),
                Col(Txt(headline,15,Ink,true),Note(body,Muted,13).Gap(0,6)),0,-1);
            var steps=Box(Col(
                Step(1,Locale.T("先在游戏中读档"),Locale.T("在 Steam 启动游戏，加载存档，停在手册、棋盘、据点或抽卡次数选择菜单。")),
                Rule(14),Step(2,Locale.T("连接后核对当前数据"),Locale.T("先连接并只读载入当前数据，检查队员和数值。实时模式不依赖上方离线槽位，不会自动写回文件。")),
                Rule(14),Step(3,Locale.T("调整数值并预览"),Locale.T("根据当前模式选择编辑页。抽卡记录从连接后开始，应用余额前请等抽卡和自动保存结束。迷宫新增装备和换装请用离线模式。")),
                Rule(14),Step(4,Locale.T("重新进入游戏菜单检查"),Locale.T("确认写入后，关闭并重新打开对应菜单。若结果符合预期，可在游戏中另存到空槽。断开连接不会撤销已写入的修改。"))),19);
            return Scroll(Col(header,warning.Gap(0,13),steps.Gap(0,13),Note(Locale.T("仅支持已核对的游戏程序版本。版本、模式对象或队伍数据不一致时会停止操作。")).Gap(2,12)));
        }
        private void ManualBackup()
        {
            if(selected==null || Live || D==null)return;
            Attempt(()=>
            {
                var file=SaveFiles.Open(selected.File);
                SaveFiles.MakeBackup(selected.File,file.Data,"manual");
                message=Locale.T("已备份磁盘文件");Draw(true);
            });
        }
        private void BackupFolder()
        {
            Attempt(()=>
            {
                string path=selected==null?SaveFiles.BackupHome:SaveFiles.BackupDir(selected.File);
                Directory.CreateDirectory(path);
                Process.Start(new ProcessStartInfo("explorer.exe","\""+path+"\""){UseShellExecute=true,WindowStyle=ProcessWindowStyle.Normal});
            });
        }
        private void Restore(Backup backup)
        {
            if(Live || selected==null)return;
            Attempt(()=>
            {
                string target=selected.File;
                var original=SaveFiles.ReadCurrentForRecovery(target);
                if(session!=null)Check(Changes.Equal(original,session.Source.Data),Locale.T("存档已在外部变化，请先重新读取。"));
                var incoming=SaveFiles.ReadBackup(target,backup.Path);
                Check(!Changes.Equal(original,incoming),Locale.T("这个备份与当前文件完全一致，无需恢复。"));
                bool locked=SaveFiles.Running();
                var content=Col(Note(Locale.T("当前磁盘文件")),Note(D==null?Locale.T("无法正常解析"):Summary(session.Source),Ink,14).Gap(0,5),Rule(),
                    Note(Locale.T("备份  ·  ")+backup),Note(Summary(GameData.Load(incoming)),Green,14).Gap(0,5),Rule(),
                    Info(locked?Locale.T("请退出游戏再恢复。"):Locale.T("将恢复整个槽位，包括主线进度。恢复前会保留当前文件。")+(Dirty?Locale.T("未写入的草稿将被丢弃。"):""),true));
                var yes=Accept(Locale.T("确认恢复"),()=>
                {
                    Check(Changes.Equal(incoming,SaveFiles.ReadBackup(target,backup.Path)),Locale.T("备份已变化，请重试。"));
                    SaveFiles.Restore(target,original,backup.Path);
                    RefreshFile(target,Locale.T("恢复成功，已核对文件内容"));
                });
                yes.IsEnabled=!locked;
                ModalWindow(Locale.T("恢复 ")+Path.GetFileName(target),target,content,600,Cancel(),yes);
            });
        }
        private UIElement BackupPage()
        {
            Subheading.Text=Locale.T("按存档路径分组   ·   自动备份和手动备份保存在 Steam 云目录之外");
            if(Live)return Box(Col(Subtitle(Locale.T("请先断开实时连接")).Centered(),Note(Locale.T("备份与恢复仅操作磁盘上的存档。")).Centered().Gap(0,10),
                ButtonFor(Locale.T("返回离线存档"),Disconnect,"dark").Centered().Gap(0,18)).Centered());
            HeadActions.Add(ButtonFor(Locale.T("打开备份目录"),BackupFolder));
            if(selected==null)return Box(Note(Locale.T("请先打开一份存档。")).Centered());
            if(D!=null)HeadActions.Add(ButtonFor(Locale.T("立即备份"),ManualBackup,"dark",Locale.T("只备份当前磁盘文件，不包含草稿")).Gap(8));
            var meta=Box(Col(Pair(Subtitle(Path.GetFileName(selected.File)),Chip(Locale.T("磁盘文件"),Soft,Muted)),Note(selected.File).Gap(0,8),
                Note(D==null?Locale.T("文件异常，可选择有效备份进行恢复。"):Summary(session.Source),Green,13).Gap(0,8)));
            var history=Col();
            try
            {
                var list=SaveFiles.ListBackups(selected.File).ToList();
                history.Add(Subtitle(Locale.T("备份历史  ·  ")+list.Count));
                if(list.Count==0)history.Add(Note(Locale.T("还没有备份。写回原档前会自动创建，也可以点击「立即备份」。")).Gap(0,13));
                foreach(var bak in list)
                {
                    var row=Pair(Col(Txt(bak.Time.ToString("yyyy-MM-dd  HH:mm:ss"),14,Ink,true),Note(bak.Description).Gap(0,4)),
                        ButtonFor(Locale.T("预览恢复"),()=>Restore(bak),"small").With(bak.Path));
                    history.Add(Rule(),row);
                }
            }
            catch(Exception ex){history.Add(Info(Detail(ex),true));}
            return Scroll(Col(meta,Info(Locale.T("备份保存磁盘上的原文件，不包含尚未写入的草稿。恢复会覆盖整个槽位，操作前请退出游戏并等待 Steam 同步。")).Gap(0,13),
                Box(history).Gap(0,13),Note(SaveFiles.BackupDir(selected.File)).Gap(2,10)));
        }
    }
}