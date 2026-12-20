using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static V3Studio.UiKit;
using static V3Studio.GameData;

namespace V3Studio
{
    public partial class Shell
    {
        private static Border Metric(string label,string value,string detail,string color=Ink)
        {
            return Box(Col(Txt(label,12.5,Muted,true),Txt(value,22,color,true).Gap(0,5,0,2),Txt(detail,11.5,Muted)),14);
        }
        private UIElement DungeonPage()
        {
            var d=D;
            var party=d.Party().ToArray();
            if(d.InDungeon && dungeonDetail!=0 && party.Contains(dungeonDetail))
            {
                int at=dungeonDetail;
                Subheading.Text=Locale.T("出战位置 ")+((at-Team)/Stride+1)+"   /   "+Catalog.Name(d.N(at))+Locale.T("   ·   修改仅限本次出战");
                HeadActions.Add(ReadingBadge(Locale.T("实时队员")).Gap(0,0,10),ButtonFor(Locale.T("返回队伍"),()=>Jump(Tab.Dungeon),"dark"));
                return Scroll(CharacterEditor(at,false));
            }
            int[] members=d.InDungeon?party:party.Select(t=>d.Master(t)).Distinct().ToArray();
            Subheading.Text=d.InDungeon?Locale.T("黑白熊的考验   /   当前出战队伍"):Live?Locale.T("黑白熊的考验   /   共用记录"):Locale.T("黑白熊的考验   /   存档队伍");
            if(d.InDungeon)HeadActions.Add(ReadingBadge(Locale.T("实时出战")));
            else if(Live)HeadActions.Add(Chip(Locale.T("未进入迷宫"),Soft,Muted));
            else HeadActions.Add(Chip(Locale.T("离线存档"),Soft,Muted));
            if(!Live && party.Length>0)HeadActions.Add(ButtonFor(Locale.T("调整编队"),ArrangeParty,"dark",Locale.T("替换或交换已有队员，不改动队伍人数")));
            var cash=d.InGacha?Metric(Locale.T("抽卡可用"),d.N(Gold).ToString("N0"),"G",Green):
                Box(Col(Txt(Locale.T("持有 G"),12.5,Muted,true),
                Pair(Numeric(Locale.T("持有 G"),d.N(Gold),0,GoldCap,(g,v)=>g.SetGold(v)),Quick(Locale.T("补满"),Locale.T("补满 G"),g=>{if(g.N(Gold)<GoldCap)g.SetGold(GoldCap);},"small").Gap(8)).Gap(0,6,0,5),
                Txt(Locale.T("可填 0 至 ")+GoldCap.ToString("N0"),11.5,Muted)),14);
            var metrics=GridCols(new double[]{-1.48,-1,-1,-1},cash.Gap(0,0,11),
                Metric(Locale.T("最深记录"),d.N(FloorRecord)+" F",Locale.T("只读 · 保留楼层进度")).Gap(0,0,11),
                Metric(Locale.T("素材种类"),d.Entries(6).Count()+"/200",Locale.T("仓库中的不同素材"),Green).Gap(0,0,11),
                Metric(Locale.T("角色卡片"),d.CardCount+"/159",Locale.T("N、S、U 三种稀有度"),Accent));
            var team=Col();
            var row=Wrap();
            if(party.Length>0)
            {
                row.Add(Quick(Locale.T("全队恢复"),Locale.T("全队恢复"),g=>{foreach(int p in members)g.Heal(p);},"small").Gap(0,0,8,4),
                    Quick(Locale.T("全队技能满级"),Locale.T("全队已有技能满级"),g=>{foreach(int p in members)g.MaxSkills(p);},"small").Gap(0,0,8,4),
                    Quick(Locale.T("全队 99 级"),Locale.T("全队 99 级"),g=>{foreach(int p in members)g.SetLevel(p,99);},"small").Gap(0,0,8,4),
                    Quick(Locale.T("全队八维 999"),Locale.T("全队八项属性最大化"),g=>{foreach(int p in members)for(int j=0;j<8;j++)g.SetTotal(p,j,999);},"small").Gap(0,0,0,4));
            }
            team.Add(Pair(Subtitle(Locale.T("出战队伍  ·  ")+party.Length+" / 4"),row));
            if(party.Length==0)team.Add(Info(Live && !d.InDungeon?
                Locale.T("尚未检测到实时出战队伍。请进入迷宫，等菜单稳定后按 F5。上次保存的编队已隐藏。"):
                Locale.T("还没有编队。请在游戏的据点菜单中选择「组成队伍」，编入已育成的角色。")).Gap(0,15));
            void EditMember(int at,int graduate)
            {
                if(!d.InDungeon){Jump(Tab.People,graduate);return;}
                if(!Commit())return;
                dungeonDetail=at;message="";Draw();
            }
            foreach(int t in party)
            {
                int source=d.Master(t),slot=(t-Team)/Stride+1;
                var who=Col(Txt(Catalog.Name(d.N(t)),14,Ink,true),Txt("Lv."+d.N(t+4)+"   ·   "+Catalog.Ranks[d.N(t+8)]+Locale.T("   ·   栏 ")+(d.N(t+12)+1),12,Muted).Gap(0,4));
                FrameworkElement Meter(int j,string color)
                {
                    int now=d.N(t+56+12*j),max=d.Effective(t,j);
                    var meter=new Grid().High(4);
                    double fraction=Math.Max(0,Math.Min(1,now/(double)max));
                    meter.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(fraction,GridUnitType.Star)});
                    meter.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-fraction,GridUnitType.Star)});
                    var back=new Border{Background=Paint("#E8EBF2"),CornerRadius=new CornerRadius(2)};
                    Grid.SetColumnSpan(back,2);
                    meter.Add(back,new Border{Background=Paint(color),CornerRadius=new CornerRadius(2)});
                    return Col(Pair(Txt(Catalog.Stats[j],12,Muted),Txt(now+" / "+max,12,Ink,true)),meter.Gap(0,8)).Gap(0,0,18);
                }
                var values=string.Join("     ",Enumerable.Range(2,6).Select(j=>Catalog.Stats[j]+" "+d.Effective(t,j)));
                var stats=Txt(values,12,Muted).With(values).Gap(41,7,0,0);
                var line=GridCols(new double[]{41,-1.15,-1.1,-1.1,0},Chip(slot.ToString("00"),Soft,Muted),who.Gap(0,0,10),
                    Meter(0,Green),Meter(1,"#5064D9"),ButtonFor(Locale.T("编辑  →"),()=>EditMember(t,source),"small",d.InDungeon?Locale.T("查看和修改当前出战状态"):Locale.T("编辑对应育成记录")));
                team.Add(Rule(11),line,stats);
            }
            if(party.Length>0)team.Add(Rule(12),Note(d.InDungeon?
                Locale.T("这里显示当前出战状态，已计入装备。点击「编辑」查看技能和装备。修改毕业记录请到「育成角色」。"):
                Locale.T("队伍与育成角色按人物和栏位配对。恢复会补满发言力和集中力。装备加成计入队员的显示数值。")));
            var links=Wrap(ButtonFor(Locale.T("前往角色卡片"),()=>Jump(Tab.Cards)).Gap(0,0,8,5),ButtonFor(Locale.T("查看素材"),()=>Jump(Tab.Materials)).Gap(0,0,8,5),
                ButtonFor(Locale.T("查看装备"),()=>Jump(Tab.Gear)));
            return Scroll(Col(d.InGacha?DrawWallet().Gap(0,0,0,13):null,metrics,Box(team).Gap(0,13),links.Gap(0,13)));
        }

        private UIElement CardPage()
        {
            var d=D;
            Subheading.Text=Locale.T("已持有 ")+d.CardCount+Locale.T(" / 159 张   ·   53 名角色   ·   点选缺少的卡片即可解锁");
            int Flag(Person c)=>d.Data[CardFlags+c.Index-1]&7;
            var list=Col();
            var query=Edit(cardQuery,Locale.T("搜索角色或系列"));
            var filter=Choose(new[]{Locale.T("全部角色"),Locale.T("尚未集齐"),Locale.T("未持有 U"),"V3",Locale.T("初代"),Locale.T("二代")},cardFilter,Locale.T("筛选角色卡"));
            var tally=Txt("",12.5,Muted);
            void UnlockMany(int mask,string label)
            {
                Modify(label,g=>{foreach(var c in Catalog.Cards)g.Unlock(c,mask);});
            }
            HeadActions.Add(ButtonFor(Locale.T("全员 U 卡"),()=>UnlockMany(4,Locale.T("解锁所有 U 卡")),"").Gap(0,0,8),
                ButtonFor(Locale.T("全部 159 张"),()=>UnlockMany(7,Locale.T("解锁全部卡片")),"dark"));
            void Populate()
            {
                cardQuery=query.Text;cardFilter=Math.Max(0,filter.SelectedIndex);
                var records=Catalog.Cards.Where(c=>Matches(cardQuery,c.Name,c.Series,c.Type,c.Id==117?Locale.T("战刃骸"):null) &&
                    (cardFilter==0 || cardFilter==1 && Flag(c)!=7 || cardFilter==2 && (Flag(c)&4)==0 ||
                     cardFilter>=3 && c.Series==new[]{"V3",Locale.T("初代"),Locale.T("二代")}[cardFilter-3])).ToList();
                tally.Text=records.Count+Locale.T(" 名");list.Children.Clear();
                list.Add(GridCols(new double[]{65,-1,78,89,89,89,75},Txt(Locale.T("作品"),12,Muted,true),Txt(Locale.T("角色"),12,Muted,true),Txt(Locale.T("类型"),12,Muted,true),
                    Txt("N",12,Muted,true).Centered(),Txt("S",12,Muted,true).Centered(),Txt("U",12,Muted,true).Centered(),Txt(Locale.T("全卡"),12,Muted,true).Centered()).Gap(5,0,5,6));
                foreach(var c in records)
                {
                    int n=Flag(c);
                    FrameworkElement Card(int j)
                    {
                        bool owns=(n&(1<<j))!=0;
                        if(owns)return Chip("✓  "+Catalog.Ranks[j],new[]{"#EDF0F7","#E2F1FD","#FFF0CA"}[j],
                            new[]{"#555E79","#19639F","#945700"}[j]).Wide(59).Centered();
                        return ButtonFor("＋ "+Catalog.Ranks[j],()=>Modify(Locale.T("解锁 ")+c.Name+" "+Catalog.Ranks[j]+Locale.T(" 卡"),g=>g.Unlock(c,1<<j)),"small").Wide(59).Centered();
                    }
                    var all=ButtonFor(Locale.T("集齐"),()=>Modify(c.Name+Locale.T(" 三张卡片"),g=>g.Unlock(c,7)),"link");
                    all.IsEnabled=n!=7;
                    string label=c.Id==117?Locale.T("江之岛盾子（骸） / 战刃骸"):c.Name;
                    list.Add(Rule(6),GridCols(new double[]{65,-1,78,89,89,89,75},Chip(c.Series),Txt(label,13.5,Ink,true).With(label),
                        Txt(c.Type,13,Muted),Card(0),Card(1),Card(2),all).Gap(5));
                }
                if(records.Count==0)list.Add(Info(Locale.T("没有符合条件的角色。")).Gap(0,12));
            }
            Populate();query.TextChanged+=(s,e)=>Populate();filter.SelectionChanged+=(s,e)=>Populate();
            var counts=Row();
            for(int j=0;j<3;j++)
            {
                int ix=j,n=Catalog.Cards.Count(x=>(Flag(x)&(1<<ix))!=0);
                counts.Add(Txt(Catalog.Ranks[ix]+"  "+n+"/53",12.5,Muted,true).Gap(14));
            }
            var toolbar=GridCols(new double[]{-1,144,63,0},SearchField(query,Locale.T("输入角色名或作品")).Gap(0,0,10),filter,tally.Gap(13),counts);
            return Box(Rows(toolbar.Gap(0,0,0,16),Scroll(list.Gap(0,0,8)),
                Note(Locale.T("仅补齐缺少的卡，保留其他卡片标志。卡片用于开始培育，已有角色的稀有度可在「育成角色」中单独调整。")).Gap(0,11)));
        }

        private UIElement BoardPage()
        {
            Subheading.Text=Live?Locale.T("培育计划   /   从当前棋盘读取"):Locale.T("培育计划   /   仅显示已中断保存的对局");
            if(!D.HasBoard)return Box(Col(Subtitle(Live?Locale.T("未检测到正在进行的棋盘"):Locale.T("这个存档没有可继续的育成对局")).Centered(),
                Note(Live?Locale.T("进入培育计划，停在可以掷骰的菜单，按 F5 重新读取。离开棋盘后会隐藏本局数据。"):Locale.T("如需编辑正在进行的游戏，请在棋盘菜单点击「连接游戏」。已毕业的角色请到「育成角色」修改。")).Wide(442).Gap(0,12),
                Row(ButtonFor(Locale.T("已毕业角色"),()=>Jump(Tab.People)).Gap(0,0,8),
                    ButtonFor(Live?Locale.T("重新读取"):Locale.T("连接游戏"),Live?(Action)Reload:Connect,"primary")).Centered().Gap(0,18)).Centered());
            Subheading.Text=(Live?Locale.T("当前棋盘"):Locale.T("中断存档"))+"   /   "+Catalog.Name(D.N(Student))+"   ·   "+Changes.Month(D.BoardTurn);
            HeadActions.Add(Live?ReadingBadge(Locale.T("实时棋盘")):Badge(Locale.T("离线对局")));
            var d=D;
            var turn=d.BoardTurn;var baseMonth=turn/12*12;
            var month=Choose(Enumerable.Range(baseMonth,12).Select(Changes.Month).ToArray(),turn%12,Locale.T("本学年的月份"));
            Watch(()=>month.SelectedIndex!=turn%12,g=>g.SetTurn(baseMonth+month.SelectedIndex),month);
            var fields=GridCols(new double[]{-1.55,-1,-1,-1},Caption(Locale.T("学年与月份"),month).Gap(0,0,10));
            for(int j=0;j<3;j++)
            {
                int index=j;var box=Numeric(Catalog.Shards[j],d.N(Shards+4*j),0,999,(g,v)=>g.SetShards(index,v));
                var slot=Caption(Catalog.Shards[j],box).Gap(0,0,j==2?0:10);Grid.SetColumn(slot,j+1);fields.Add(slot);
            }
            var more=Quick(Locale.T("三色各 999"),Locale.T("三色碎片补满"),g=>{for(int j=0;j<3;j++)g.SetShards(j,999);},"small");
            var back=Quick(Locale.T("回到本学年 4 月"),Locale.T("重设本学年月份"),g=>g.SetTurn(baseMonth),"small").Gap(8);
            var area=Box(Col(Pair(Subtitle(Locale.T("育成进度")),Row(more,back)),fields.Gap(0,13),
                Note(Locale.T("月份仅限同一学年，调整可能影响事件。修改前请核对角色与进度。")).Gap(0,10)));
            return Scroll(Col(area.Gap(0,0,0,12),BoardHand().Gap(0,0,0,12),CharacterEditor(Student,true),BoardExtras().Gap(0,12)));
        }
    }
}