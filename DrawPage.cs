using Microsoft.Win32;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using static V3Studio.GameData;
using static V3Studio.UiKit;

namespace V3Studio
{
    public partial class Shell
    {
        private int drawScope,drawType,drawRank,drawOutcome,drawTender,drawLevel,drawPage;
        private string drawQuery="";
        private Border DrawWallet()
        {
            var source=session.Source;
            bool can=D.Gacha.Ready && !stale;
            string amount(int pos)=>source.N(pos).ToString("N0");
            var input=Numeric(Locale.T("持有 G"),D.N(Gold),0,GoldCap,(g,n)=>g.SetGold(n)).Wide(135);
            var fill=Quick(Locale.T("补满"),Locale.T("补满 G"),g=>g.SetGold(GoldCap),"small");
            var sync=Quick(Locale.T("按钱包同步"),Locale.T("按钱包同步"),g=>g.SetGold(source.N(LiveWallet)),"small");
            input.IsEnabled=fill.IsEnabled=can;sync.IsEnabled=can && source.N(LiveWallet)<=GoldCap;
            var info=Pair(Wrap(Subtitle(Locale.T("持有 G")).Gap(0,0,12),Chip(can?Locale.T("抽卡 · 可编辑"):Locale.T("抽卡中 · 只读"),
                can?"#DBF6ED":"#FFF1D4",can?Green:"#935800")),
                tab==Tab.Draws?null:ButtonFor(Locale.T("抽卡统计"),()=>Jump(Tab.Draws),"link"));
            var values=Wrap(Txt(Locale.T("可用 ")+amount(Gold),13,Ink,true).Gap(0,0,17,4),
                Txt(Locale.T("钱包 ")+amount(LiveWallet),13,source.GoldMismatch?Accent:Muted,true).Gap(0,0,17,4),
                Txt(Locale.T("显示 ")+amount(LiveDisplay),13,Muted,true).Gap(0,0,0,4));
            return Box(Col(info,Pair(values,Row(input,fill.Gap(8),source.GoldMismatch?sync.Gap(7):null)).Gap(0,7),
                Note(!can?Locale.T("请回到选择抽卡次数的菜单，等确认、动画和自动保存结束。"):
                    source.GoldMismatch?Locale.T("余额不一致。可按钱包同步，或输入目标值，预览后同时更新三处。"):
                    Locale.T("输入目标值后预览并应用，将同步抽卡可用余额、钱包和显示。"),source.GoldMismatch?Accent:Muted,12).Gap(0,5)),14);
        }
        private static Border OddsPanel(DrawOdds r,bool estimate=false,DrawBatch receipt=null)
        {
            if(r==null)
            {
                if(receipt!=null)return Box(Note(Locale.T("未记录抽卡机等级和概率")),10);
                return Box(Wrap(Txt(Locale.T("等待抽卡机数据"),13,Ink,true).Gap(0,0,12),
                    Note(Locale.T("连接并进入抽卡菜单后显示实时等级和概率。"))),12);
            }
            var label=receipt!=null?Locale.T("抽卡时的机器"):estimate?Locale.T("按最深记录推算"):Locale.T("当前抽卡机");
            var panel=Wrap(Row(Txt(label,13,Ink,true),Chip(r.Label,"#EAE8FF","#4D3CA0",13).Gap(8)).Gap(0,2,18,2),
                Row(Txt(Locale.T("G 抽卡概率"),12,Muted,true),
                    Txt("N  "+DrawOdds.Percent(r.N),13,Ink,true).Gap(11),
                    Txt("S  "+DrawOdds.Percent(r.S),13,"#226FBC",true).Gap(13),
                    Txt("U  "+DrawOdds.Percent(r.U),13,"#9A600D",true).Gap(13)).Gap(0,3,19,2));
            if(receipt!=null && receipt.Tender!=0)
                panel.Add(Chip(Locale.T("用券保底")+"   "+Catalog.Ranks[receipt.Tender]+" 100%","#DDF6EE",Green).Gap(0,2));
            else if(receipt==null)
                panel.Add(Txt(Locale.T("单抽")+" "+r.Single.ToString("N0")+" G   ·   "+Locale.T("十连")+" "+r.Ten.ToString("N0")+" G",12,Muted).Gap(0,4,0,2));
            return Box(panel,11);
        }
        private Border CurrentOdds()
        {
            if(!Live && D?.Ready==true)return OddsPanel(DrawOdds.Estimate(D.N(FloorRecord)),true);
            if(!Live || exited || monitorError!="")return OddsPanel(null);
            if(!paused && lastDraw!=null)return OddsPanel(lastDraw.Odds);
            if(!stale && D?.InGacha==true)return OddsPanel(D.Gacha.Odds);
            if(!stale && D?.InDungeon==true)return OddsPanel(DrawOdds.Estimate(D.N(FloorRecord)),true);
            return OddsPanel(null);
        }
        private bool MatchPull(Pull c)=>(drawRank==0 || drawRank==c.Rank+1) &&
            (drawOutcome==0 || c.Repeat==(drawOutcome==2)) &&
            (string.IsNullOrWhiteSpace(drawQuery) || c.Name.IndexOf(drawQuery.Trim(),StringComparison.OrdinalIgnoreCase)>=0);
        private DrawBatch[] FilterDraws()=>drawLog.Batches.AsEnumerable().Reverse().Where(b=>
            (drawScope==0 || drawLog.Current.Contains(b.Id)) &&
            (drawLevel==0 || b.Odds?.Level==drawLevel) &&
            (drawType==0 || b.Cards.Length==(drawType==1?1:10)) &&
            (drawTender==0 || drawTender==b.Tender+1) && b.Cards.Any(MatchPull)).ToArray();
        private static string Rewards(DrawBatch b)=>string.Join("    ",b.Materials.Select(m=>Catalog.ItemName(m.Key)+" × "+m.Value));
        private static string Stamp(DrawBatch b)=>b.When.ToLocalTime().ToString("MM-dd  HH:mm:ss");
        private void ShowBatch(DrawBatch b,bool previous=false)
        {
            var tiles=Tiles(b.Cards.Length==1?1:5);
            for(int i=0;i<b.Cards.Length;i++)
            {
                var c=b.Cards[i];
                var name=Note(c.Name,Ink,13).With(c.Name);
                tiles.Add(Box(Col(Pair(Txt((i+1).ToString("00"),12,Muted),Rank(c.Rank)),name.Gap(0,7,0,6),
                    Txt(c.Repeat?Locale.T("重复"):Locale.T("新卡"),12,c.Repeat?Muted:Green,true)),11,c.Rank==2?"#FFF8E9":c.Rank==1?"#F1F8FF":"#F8F9FC").Gap(0,0,7,8));
            }
            var reward=b.Materials.Length==0?null:Col(Rule(9),Subtitle(Locale.T("重复卡折算素材")),Note(Rewards(b),Ink,13).Gap(0,8),
                Note(Locale.T("实际入库数量受仓库上限影响。")).Gap(0,6));
            ModalWindow(previous?Locale.T("机器保留的上批结果"):Locale.T("抽卡详情"),previous?Locale.T("未核对扣款，不计入统计。"):
                b.When.ToLocalTime().ToString("yyyy-MM-dd  HH:mm:ss")+"   ·   "+b.Mode+"   ·   "+b.Type+"   ·   "+b.Cost.ToString("N0")+" "+b.Currency+
                "   ·   "+Locale.T("剩余 ")+b.Remaining.ToString("N0")+" "+b.Currency,
                Pane(Col(previous?null:OddsPanel(b.Odds,false,b).Gap(0,0,0,12),tiles,reward)),b.Cards.Length==1?540:840,Cancel(Locale.T("关闭")));
        }
        private void ExportDraws()
        {
            var batches=FilterDraws();if(batches.Length==0){Alert(Locale.T("没有匹配记录"),Locale.T("请检查筛选条件。"));return;}
            var dialog=new SaveFileDialog{Title=Locale.T("导出抽卡明细"),FileName="V3-Draws-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".csv",
                DefaultExt=".csv",AddExtension=true,Filter="CSV (*.csv)|*.csv",OverwritePrompt=true};
            if(dialog.ShowDialog(this)!=true)return;
            Attempt(()=>
            {
                DrawLog.Export(dialog.FileName,batches,MatchPull);
                Alert(Locale.T("已导出抽卡明细"),dialog.FileName+"\n\n"+Locale.T("每张卡一行。每批的消费和折算素材仅在该批首行列出。"));
            });
        }
        private void ClearDraws()
        {
            if(otherRecorder){Alert(Locale.T("另一窗口正在记录"),Locale.T("请在记录窗口查看最新批次。该窗口暂停或断开后，此处会继续记录。"));return;}
            ModalWindow(Locale.T("清空抽卡记录"),"",Info(Locale.T("将删除本机全部抽卡记录，包括当前筛选范围之外的记录。不会改变游戏数据或已导出的 CSV。此操作无法撤销。"),true),
                525,Cancel(),Accept(Locale.T("确认清空"),()=>{drawLog.Clear();drawPage=0;ResetDrawBaseline();refreshDraws?.Invoke();}));
        }
        private UIElement DrawsPage()
        {
            Subheading.Text=Locale.T("本机记录   /   抽卡批次与逐卡明细");
            if(Live)HeadActions.Add(ButtonFor(paused?Locale.T("继续记录"):Locale.T("暂停记录"),()=>
            {
                if(!Commit())return;
                paused=!paused;if(paused)EndDrawMonitor();else StartDrawMonitor();Draw(true);
            },"small").Gap(0,0,8));
            HeadActions.Add(ButtonFor(Locale.T("导出 CSV"),ExportDraws,"dark").Gap(0,0,8),ButtonFor(Locale.T("清空记录"),ClearDraws,"small"));
            var status=new ContentControl();var odds=new ContentControl();var summary=new ContentControl();var page=new ContentControl();
            var query=Edit(drawQuery,Locale.T("搜索角色"));
            void Refresh(){drawPage=0;refreshDraws?.Invoke();}
            ComboBox Filter(string[] values,int selected,Action<int> set,string hint)
            {
                var cb=Choose(values,selected,hint);
                cb.SelectionChanged+=(s,e)=>{if(cb.SelectedIndex>=0){set(cb.SelectedIndex);Refresh();}};
                return cb.Gap(0,0,8);
            }
            var levels=new[]{Locale.T("全部等级")}.Concat(Enumerable.Range(1,10).Select(n=>"Lv."+n)).ToArray();
            var level=Filter(levels,drawLevel,v=>drawLevel=v,Locale.T("抽卡机等级")).Wide(132).Gap(12);
            var filters=GridCols(new double[]{-1.05,-1,-1,-1,-1,-1.33},
                Filter(new[]{Locale.T("全部记录"),Locale.T("本次启动")},drawScope,v=>drawScope=v,Locale.T("统计范围")),
                Filter(new[]{Locale.T("全部方式"),Locale.T("单抽"),Locale.T("十连")},drawType,v=>drawType=v,Locale.T("抽卡方式")),
                Filter(new[]{Locale.T("全部支付"),"G",Locale.T("S 券"),Locale.T("U 券")},drawTender,v=>drawTender=v,Locale.T("支付方式")),
                Filter(new[]{Locale.T("全部稀有度"),"N","S","U"},drawRank,v=>drawRank=v,Locale.T("稀有度")),
                Filter(new[]{Locale.T("全部结果"),Locale.T("新卡"),Locale.T("重复")},drawOutcome,v=>drawOutcome=v,Locale.T("结果")),
                SearchField(query,Locale.T("搜索角色")));
            query.TextChanged+=(s,e)=>{drawQuery=query.Text;Refresh();};
            refreshDraws=()=>
            {
                drawViewPending=false;
                var batches=FilterDraws();var cards=batches.SelectMany(b=>b.Cards).Where(MatchPull).ToArray();
                int n=cards.Length,fresh=cards.Count(c=>!c.Repeat);
                string rate(int v)=>n==0?"—":(v*100.0/n).ToString("0.0")+"%";
                bool mismatch=lastDraw?.Unsynced==true || (!stale && session?.Source.GoldMismatch==true);
                string badge=!Live?Locale.T("未连接"):exited?Locale.T("已停止"):paused?Locale.T("已暂停"):
                    otherRecorder?Locale.T("另一窗口正在记录"):mismatch?Locale.T("等待同步 G"):
                    lastDraw==null?Locale.T("等待进入抽卡"):Locale.T("正在记录");
                var last=drawTracker.Previous;
                var state=Wrap(Chip(badge,mismatch?"#FFF1D4":Live && !paused && lastDraw!=null?"#DDF6EE":Soft,
                    mismatch?"#935800":Live && !paused?Green:Muted).Gap(0,0,9),
                    Note(otherRecorder?Locale.T("请在记录窗口查看最新批次。该窗口暂停或断开后，此处会继续记录。"):
                        Locale.T("只统计连接后核对到扣款的批次。最小化时继续记录。"),Muted,12));
                odds.Content=CurrentOdds();
                var top=Col(Pair(state,last==null?null:ButtonFor(Locale.T("查看上批 · 未计入"),()=>ShowBatch(last,true),"link")));
                if(!string.IsNullOrEmpty(drawLog.Warning))top.Add(Info(drawLog.Warning,true).Gap(0,7));
                if(drawLog.Skipped!=0)top.Add(Note(Locale.T("已跳过异常或重复记录 ")+drawLog.Skipped,Accent).Gap(0,5));
                if(Live && monitorError!="")top.Add(Note(monitorError,Accent).Gap(0,5));
                status.Content=top;
                var metrics=Tiles(5);
                metrics.Add(Metric(Locale.T("匹配抽数"),n.ToString("N0"),batches.Length+Locale.T(" 批")).Gap(0,0,9),
                    Metric(Locale.T("新卡"),fresh.ToString("N0"),Locale.T("重复 ")+(n-fresh),Green).Gap(0,0,9));
                for(int i=0;i<3;i++)
                {
                    int count=cards.Count(c=>c.Rank==i);
                    metrics.Add(Metric(Catalog.Ranks[i],count.ToString("N0"),Locale.T("实抽")+" "+rate(count),i==2?"#A46A0D":i==1?"#226FBC":Muted).Gap(0,0,i==2?0:9));
                }
                long money=batches.Where(b=>b.Tender==0).Sum(x=>(long)x.Cost);
                var payment=Wrap(Txt(Locale.T("单抽 ")+batches.Count(b=>b.Cards.Length==1),13,Ink,true).Gap(0,0,14),
                    Txt(Locale.T("十连 ")+batches.Count(b=>b.Cards.Length==10),13,Ink,true).Gap(0,0,18),
                    Txt(Locale.T("合计 ")+money.ToString("N0")+" G",13,Green,true).Gap(0,0,16),
                    Txt(Locale.T("S 券 × ")+batches.Count(b=>b.Tender==1)+Locale.T("     U 券 × ")+batches.Count(b=>b.Tender==2),13,Muted,true));
                summary.Content=Col(metrics,payment.Gap(3,10),
                    drawOutcome!=0 || drawRank!=0 || drawQuery!=""?Note(Locale.T("抽数和比例按匹配的卡片计算，花费按对应的完整批次计算。")).Gap(3,6):null);
                if(batches.Length==0)
                {
                    var empty=drawLog.Batches.Count==0;
                    page.Content=Box(Col(Subtitle(empty?Locale.T("还没有抽卡记录"):Locale.T("没有匹配记录")).Centered(),
                        Note(empty?Locale.T("连接游戏后，在抽卡次数菜单停留片刻，再开始抽卡。无法从卡片收藏还原以往的抽卡顺序和花费。"):Locale.T("请检查筛选条件。")).Gap(0,10).Centered(),
                        !Live && empty?ButtonFor(Locale.T("连接游戏"),Connect,"dark").Gap(0,14).Centered():null),26);
                    return;
                }
                const int per=10;
                int pages=(batches.Length+per-1)/per;
                drawPage=Math.Min(drawPage,pages-1);
                var list=Col();
                void Go(int delta){drawPage+=delta;refreshDraws();}
                var previous=ButtonFor(Locale.T("上一页"),()=>Go(-1),"small");previous.IsEnabled=drawPage>0;
                var next=ButtonFor(Locale.T("下一页"),()=>Go(1),"small");next.IsEnabled=drawPage<pages-1;
                list.Add(Pair(Subtitle(Locale.T("抽卡批次")),Row(previous,Txt((drawPage+1)+" / "+pages,12,Muted,true).Gap(9,0,9),next)));
                foreach(var b in batches.Skip(per*drawPage).Take(per))
                {
                    var matched=b.Cards.Where(MatchPull).ToList();
                    string desc=string.Join("   ",matched.Select(c=>c.Grade+" "+c.Name+(c.Repeat?"":" ＋")));
                    string method=b.Type+(b.Odds==null?"":" · "+b.Odds.Label);
                    var row=GridCols(new double[]{-1.55,-1.28,-1.12,-1.1,-1.5,0},Txt(Stamp(b),12,Muted).With(b.When.ToLocalTime().ToString("F")),
                        Txt(method,12,Ink,true).With(method),Txt(b.Cost.ToString("N0")+" "+b.Currency,13,Green,true),
                        Txt(Locale.T("新卡 ")+b.NewCount+" / "+b.Cards.Length,12,Muted),
                        Txt(string.Join("   ",Enumerable.Range(0,3).Select(i=>Catalog.Ranks[i]+" "+b.Cards.Count(c=>c.Rank==i))),12,Ink,true),
                        ButtonFor(Locale.T("详情 →"),()=>ShowBatch(b),"small"));
                    list.Add(Rule(10),row,Txt(desc,12,Muted).With(desc).Gap(0,6));
                }
                page.Content=Box(list,14);
            };
            refreshDraws();
            return Scroll(Col(D?.InGacha==true?DrawWallet().Gap(0,0,0,13):null,Pair(odds,level).Gap(0,0,0,10),status,filters.Gap(0,12),summary.Gap(0,11),page.Gap(0,13)));
        }
    }
}
