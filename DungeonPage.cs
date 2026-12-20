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
                Subheading.Text="出战位置 "+((at-Team)/Stride+1)+"   /   "+Catalog.Name(d.N(at))+"   ·   修改仅限本次出战";
                HeadActions.Add(ReadingBadge("实时队员").Gap(0,0,10),ButtonFor("返回队伍",()=>Jump(Tab.Dungeon),"dark"));
                return Scroll(CharacterEditor(at,false));
            }
            int[] members=d.InDungeon?party:party.Select(t=>d.Master(t)).Distinct().ToArray();
            Subheading.Text=d.InDungeon?"黑白熊的考验   /   当前出战队伍":Live?"黑白熊的考验   /   共用记录":"黑白熊的考验   /   存档队伍";
            if(d.InDungeon)HeadActions.Add(ReadingBadge("实时出战"));
            else if(Live)HeadActions.Add(Chip("未进入迷宫",Soft,Muted));
            else HeadActions.Add(Chip("离线存档",Soft,Muted));
            if(!Live && party.Length>0)HeadActions.Add(ButtonFor("调整编队",ArrangeParty,"dark","替换或交换已有队员，不改动队伍人数"));
            var gold=Numeric("持有 G",d.N(Gold),0,GoldCap,(g,v)=>g.SetGold(v));
            var cash=Box(Col(Txt("持有 G",12.5,Muted,true),
                Pair(gold,Quick("补满","补满 G",g=>{if(g.N(Gold)<GoldCap)g.SetGold(GoldCap);},"small").Gap(8)).Gap(0,6,0,5),
                Txt("可填 0 至 "+GoldCap.ToString("N0"),11.5,Muted)),14);
            var metrics=GridCols(new double[]{-1.48,-1,-1,-1},cash.Gap(0,0,11),
                Metric("最深记录",d.N(FloorRecord)+" F","只读 · 保留楼层进度").Gap(0,0,11),
                Metric("素材种类",d.Entries(6).Count()+"/200","仓库中的不同素材",Green).Gap(0,0,11),
                Metric("角色卡片",d.CardCount+"/159","N、S、U 三种稀有度",Accent));
            var team=Col();
            var row=Wrap();
            if(party.Length>0)
            {
                row.Add(Quick("全队恢复","全队恢复",g=>{foreach(int p in members)g.Heal(p);},"small").Gap(0,0,8,4),
                    Quick("全队技能满级","全队已有技能满级",g=>{foreach(int p in members)g.MaxSkills(p);},"small").Gap(0,0,8,4),
                    Quick("全队 99 级","全队 99 级",g=>{foreach(int p in members)g.SetLevel(p,99);},"small").Gap(0,0,8,4),
                    Quick("全队八维 999","全队八项属性最大化",g=>{foreach(int p in members)for(int j=0;j<8;j++)g.SetTotal(p,j,999);},"small").Gap(0,0,0,4));
            }
            team.Add(Pair(Subtitle("出战队伍  ·  "+party.Length+" / 4"),row));
            if(party.Length==0)team.Add(Info(Live && !d.InDungeon?
                "尚未检测到实时出战队伍。请进入迷宫，等菜单稳定后按 F5。上次保存的编队已隐藏。":
                "还没有编队。请在游戏的据点菜单中选择「组成队伍」，编入已育成的角色。").Gap(0,15));
            void EditMember(int at,int graduate)
            {
                if(!d.InDungeon){Jump(Tab.People,graduate);return;}
                if(!Commit())return;
                dungeonDetail=at;message="";Draw();
            }
            foreach(int t in party)
            {
                int source=d.Master(t),slot=(t-Team)/Stride+1;
                var who=Col(Txt(Catalog.Name(d.N(t)),14,Ink,true),Txt("Lv."+d.N(t+4)+"   ·   "+Catalog.Ranks[d.N(t+8)]+"   ·   栏 "+(d.N(t+12)+1),12,Muted).Gap(0,4));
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
                    Meter(0,Green),Meter(1,"#5064D9"),ButtonFor("编辑  →",()=>EditMember(t,source),"small",d.InDungeon?"查看和修改当前出战状态":"编辑对应育成记录"));
                team.Add(Rule(11),line,stats);
            }
            if(party.Length>0)team.Add(Rule(12),Note(d.InDungeon?
                "这里显示当前出战状态，已计入装备。点击「编辑」查看技能和装备。修改毕业记录请到「育成角色」。":
                "队伍与育成角色按人物和栏位配对。恢复会补满发言力和集中力。装备加成计入队员的显示数值。"));
            var links=Wrap(ButtonFor("前往角色卡片",()=>Jump(Tab.Cards)).Gap(0,0,8,5),ButtonFor("查看素材",()=>Jump(Tab.Materials)).Gap(0,0,8,5),
                ButtonFor("查看装备",()=>Jump(Tab.Gear)));
            return Scroll(Col(metrics,Box(team).Gap(0,13),links.Gap(0,13)));
        }

        private UIElement CardPage()
        {
            var d=D;
            Subheading.Text="已持有 "+d.CardCount+" / 159 张   ·   53 名角色   ·   点选缺少的卡片即可解锁";
            int Flag(Person c)=>d.Data[CardFlags+c.Index-1]&7;
            var list=Col();
            var query=Edit(cardQuery,"搜索角色或系列");
            var filter=Choose(new[]{"全部角色","尚未集齐","未持有 U","V3","初代","二代"},cardFilter,"筛选角色卡");
            var tally=Txt("",12.5,Muted);
            void UnlockMany(int mask,string label)
            {
                Modify(label,g=>{foreach(var c in Catalog.Cards)g.Unlock(c,mask);});
            }
            HeadActions.Add(ButtonFor("全员 U 卡",()=>UnlockMany(4,"解锁所有 U 卡"),"").Gap(0,0,8),
                ButtonFor("全部 159 张",()=>UnlockMany(7,"解锁全部卡片"),"dark"));
            void Populate()
            {
                cardQuery=query.Text;cardFilter=Math.Max(0,filter.SelectedIndex);
                var records=Catalog.Cards.Where(c=>Matches(cardQuery,c.Name,c.Series,c.Type,c.Id==117?"战刃骸":null) &&
                    (cardFilter==0 || cardFilter==1 && Flag(c)!=7 || cardFilter==2 && (Flag(c)&4)==0 ||
                     cardFilter>=3 && c.Series==new[]{"V3","初代","二代"}[cardFilter-3])).ToList();
                tally.Text=records.Count+" 名";list.Children.Clear();
                list.Add(GridCols(new double[]{65,-1,78,89,89,89,75},Txt("作品",12,Muted,true),Txt("角色",12,Muted,true),Txt("类型",12,Muted,true),
                    Txt("N",12,Muted,true).Centered(),Txt("S",12,Muted,true).Centered(),Txt("U",12,Muted,true).Centered(),Txt("全卡",12,Muted,true).Centered()).Gap(5,0,5,6));
                foreach(var c in records)
                {
                    int n=Flag(c);
                    FrameworkElement Card(int j)
                    {
                        bool owns=(n&(1<<j))!=0;
                        if(owns)return Chip("✓  "+Catalog.Ranks[j],new[]{"#EDF0F7","#E2F1FD","#FFF0CA"}[j],
                            new[]{"#555E79","#19639F","#945700"}[j]).Wide(59).Centered();
                        return ButtonFor("＋ "+Catalog.Ranks[j],()=>Modify("解锁 "+c.Name+" "+Catalog.Ranks[j]+" 卡",g=>g.Unlock(c,1<<j)),"small").Wide(59).Centered();
                    }
                    var all=ButtonFor("集齐",()=>Modify(c.Name+" 三张卡片",g=>g.Unlock(c,7)),"link");
                    all.IsEnabled=n!=7;
                    string label=c.Id==117?"江之岛盾子（骸） / 战刃骸":c.Name;
                    list.Add(Rule(6),GridCols(new double[]{65,-1,78,89,89,89,75},Chip(c.Series),Txt(label,13.5,Ink,true).With(label),
                        Txt(c.Type,13,Muted),Card(0),Card(1),Card(2),all).Gap(5));
                }
                if(records.Count==0)list.Add(Info("没有符合条件的角色。").Gap(0,12));
            }
            Populate();query.TextChanged+=(s,e)=>Populate();filter.SelectionChanged+=(s,e)=>Populate();
            var counts=Row();
            for(int j=0;j<3;j++)
            {
                int ix=j,n=Catalog.Cards.Count(x=>(Flag(x)&(1<<ix))!=0);
                counts.Add(Txt(Catalog.Ranks[ix]+"  "+n+"/53",12.5,Muted,true).Gap(14));
            }
            var toolbar=GridCols(new double[]{-1,144,63,0},SearchField(query,"输入角色名或作品").Gap(0,0,10),filter,tally.Gap(13),counts);
            return Box(Rows(toolbar.Gap(0,0,0,16),Scroll(list.Gap(0,0,8)),
                Note("仅补齐缺少的卡，保留其他卡片标志。卡片用于开始培育，已有角色的稀有度可在「育成角色」中单独调整。").Gap(0,11)));
        }

        private UIElement BoardPage()
        {
            Subheading.Text=Live?"培育计划   /   从当前棋盘读取":"培育计划   /   仅显示已中断保存的对局";
            if(!D.HasBoard)return Box(Col(Subtitle(Live?"未检测到正在进行的棋盘":"这个存档没有可继续的育成对局").Centered(),
                Note(Live?"进入培育计划，停在可以掷骰的菜单，按 F5 重新读取。离开棋盘后会隐藏本局数据。":"如需编辑正在进行的游戏，请在棋盘菜单点击「连接游戏」。已毕业的角色请到「育成角色」修改。").Wide(442).Gap(0,12),
                Row(ButtonFor("已毕业角色",()=>Jump(Tab.People)).Gap(0,0,8),
                    ButtonFor(Live?"重新读取":"连接游戏",Live?(Action)Reload:Connect,"primary")).Centered().Gap(0,18)).Centered());
            Subheading.Text=(Live?"当前棋盘":"中断存档")+"   /   "+Catalog.Name(D.N(Student))+"   ·   "+Changes.Month(D.BoardTurn);
            HeadActions.Add(Live?ReadingBadge("实时棋盘"):Badge("离线对局"));
            var d=D;
            var turn=d.BoardTurn;var baseMonth=turn/12*12;
            var month=Choose(Enumerable.Range(baseMonth,12).Select(Changes.Month).ToArray(),turn%12,"本学年的月份");
            Watch(()=>month.SelectedIndex!=turn%12,g=>g.SetTurn(baseMonth+month.SelectedIndex),month);
            var fields=GridCols(new double[]{-1.55,-1,-1,-1},Caption("学年与月份",month).Gap(0,0,10));
            for(int j=0;j<3;j++)
            {
                int index=j;var box=Numeric(Catalog.Shards[j],d.N(Shards+4*j),0,999,(g,v)=>g.SetShards(index,v));
                var slot=Caption(Catalog.Shards[j],box).Gap(0,0,j==2?0:10);Grid.SetColumn(slot,j+1);fields.Add(slot);
            }
            var more=Quick("三色各 999","三色碎片补满",g=>{for(int j=0;j<3;j++)g.SetShards(j,999);},"small");
            var back=Quick("回到本学年 4 月","重设本学年月份",g=>g.SetTurn(baseMonth),"small").Gap(8);
            var area=Box(Col(Pair(Subtitle("育成进度"),Row(more,back)),fields.Gap(0,13),
                Note("月份仅限同一学年，调整可能影响事件。修改前请核对角色与进度。").Gap(0,10)));
            return Scroll(Col(area.Gap(0,0,0,12),BoardHand().Gap(0,0,0,12),CharacterEditor(Student,true),BoardExtras().Gap(0,12)));
        }
    }
}