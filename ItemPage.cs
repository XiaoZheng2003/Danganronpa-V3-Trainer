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
        private static readonly int[] TopGear={1020,1040,1060,1080,1120,1140,1160,1180};
        private UIElement ItemPage(bool mat)
        {
            var d=D;
            string type=mat?Locale.T("素材"):Locale.T("装备");
            var available=Catalog.Items.Values.Where(x=>(x.Kind==6)==mat).OrderBy(x=>x.Id).ToList();
            var counts=d.AllEntries().Where(x=>(x.Kind==6)==mat).GroupBy(x=>x.Id).ToDictionary(g=>g.Key,g=>mat?g.First().Quantity:g.Count());
            int Owned(int id)=>counts.TryGetValue(id,out int n)?n:0;
            var first=available.FirstOrDefault(x=>Owned(x.Id)>0)??available[0];
            int selectedId=mat?matId:gearId;
            if(!available.Any(x=>x.Id==selectedId))selectedId=first.Id;
            if(mat)matId=selectedId;else gearId=selectedId;
            var item=Catalog.Items[selectedId];
            Subheading.Text=Locale.T("已持有 ")+available.Count(x=>Owned(x.Id)>0)+" / "+available.Count+Locale.T(" 种   ·   ")+
                (mat?Locale.T("每种 1 至 99 个"):Locale.T("每个部位最多 300 件，已装备的物品计入库存"));
            if(mat)
            {
                HeadActions.Add(Quick(Locale.T("已有补至 99"),Locale.T("已有素材补至 99"),g=>g.FillMaterials(false,99)));
                if(!Live)HeadActions.Add(Quick(Locale.T("全素材 99"),Locale.T("全素材补至 99"),g=>g.FillMaterials(true,99),"dark").Gap(8));
            }
            else if(!Live)
            {
                HeadActions.Add(Quick(Locale.T("全装备各 1 件"),Locale.T("补齐 200 种装备"),g=>g.CompleteSet(available.Select(x=>x.Id).ToArray(),1),"",Locale.T("仅补充缺少的装备")).Gap(0,0,8),
                    Quick(Locale.T("V3 装备各 4 件"),Locale.T("补齐四套 V3 装备"),g=>g.CompleteSet(TopGear,4),"dark",Locale.T("四种 V3 武器及帽子、制服、运动鞋、护身符，每种至少四件")));
            }
            var query=Edit(mat?matQuery:gearQuery,Locale.T("按名称或编号搜索")+type);
            var filters=mat?new[]{Locale.T("全部素材"),Locale.T("已持有"),Locale.T("未持有"),Locale.T("少于 99")}:new[]{Locale.T("全部装备"),Locale.T("已持有"),Locale.T("未持有"),Locale.T("武器"),Locale.T("头部"),Locale.T("身体"),Locale.T("鞋子"),Locale.T("饰品")};
            var filter=Choose(filters,mat?matFilter:gearFilter,Locale.T("筛选")+type).Wide(111);
            var list=new ListBox().With(type+Locale.T("列表"));
            var summary=Txt("",12,Muted);
            bool building=false;
            void Populate()
            {
                int f=Math.Max(0,filter.SelectedIndex);
                if(mat){matQuery=query.Text;matFilter=f;}else{gearQuery=query.Text;gearFilter=f;}
                building=true;list.Items.Clear();
                foreach(var t in available.Where(x=>Matches(query.Text,x.Name,x.Id.ToString(),mat?x.Location:Catalog.Slots[x.Kind],mat?null:x.Bonus)))
                {
                    int held=Owned(t.Id);
                    if(f==1 && held==0 ||f==2 && held>0 || f>=3 && (mat?held>=99:t.Kind!=f-2))continue;
                    string code=mat?t.Id.ToString():Catalog.Slots[t.Kind];
                    var badge=held>0?Badge("× "+held):Chip(Locale.T("未持有"),Soft,Muted,11.5);
                    var line=GridCols(new double[]{51,-1,0},Txt(code,12,Muted),Txt(t.Name,13.5,Ink,true).Gap(0,0,6),badge);
                    var entry=new ListBoxItem{Tag=t.Id,Content=line,Padding=new Thickness(9,7,9,7)}.With(t.Id+"  "+t.Name);
                    list.Items.Add(entry);if(t.Id==selectedId)entry.IsSelected=true;
                }
                summary.Text=list.Items.Count==0?Locale.T("没有符合条件的物品"):Locale.T("匹配 ")+list.Items.Count+Locale.T(" 种")+type;
                if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
                building=false;
            }
            Populate();
            query.TextChanged+=(o,e)=>Populate();filter.SelectionChanged+=(o,e)=>Populate();
            list.SelectionChanged+=(o,e)=>
            {
                if(building || !(list.SelectedItem is ListBoxItem pick))return;
                int next=(int)pick.Tag;
                if(next==selectedId)return;
                if(!Commit()){Populate();return;}
                if(mat)matId=next;else gearId=next;
                message="";Draw();
            };
            var search=Pair(SearchField(query,Locale.T("搜索名称或编号")).Gap(0,0,8),filter).Gap(0,0,0,10);
            var index=Box(Rows(search,list,summary.Gap(4,8)),13).Gap(0,0,13);
            int owned=Owned(item.Id);
            var title=Note(item.Name,Ink,21);title.FontWeight=FontWeights.Bold;
            var details=Col(Row(Chip(Catalog.Slots[item.Kind],Pale,Accent),Txt("ID  "+item.Id,12,Muted,true).Gap(10)),
                title.Gap(0,12),Txt(Locale.T("持有 ")+owned+(mat?Locale.T(" 个"):Locale.T(" 件")),14,owned>0?Green:Muted,true).Gap(0,8),Rule());
            if(mat)
            {
                if(Live && owned==0)details.Add(Info(Locale.T("实时模式仅能修改已持有的素材。要补齐缺少的种类，请切换到离线存档。")));
                else
                {
                    int init=Math.Max(1,owned);
                    var box=Numeric(Locale.T("素材数量"),init,1,99,(g,v)=>g.SetMaterial(item.Id,v));
                    var set=ButtonFor(owned>0?Locale.T("暂存数量"):Locale.T("加入仓库"),()=>
                    {
                        if(!Attempt(()=>Number(box,Locale.T("素材数量"),1,99)))return;
                        Modify(Locale.T("设置 ")+item.Name,g=>g.SetMaterial(item.Id,Number(box,Locale.T("素材数量"),1,99)));
                    },"dark");
                    details.Add(Caption(Locale.T("目标数量"),Pair(box.Gap(0,0,8),set)),
                        Wrap(Quick(Locale.T("设为 10"),Locale.T("设置 ")+item.Name,g=>g.SetMaterial(item.Id,10),"small").Gap(0,0,7,4),
                            Quick(Locale.T("设为 50"),Locale.T("设置 ")+item.Name,g=>g.SetMaterial(item.Id,50),"small").Gap(0,0,7,4),
                            Quick(Locale.T("设为 99"),Locale.T("设置 ")+item.Name,g=>g.SetMaterial(item.Id,99),"small").Gap(0,0,7,4)).Gap(0,12));
                }
                details.Add(Rule(),Pair(Txt(Locale.T("掉落区域"),13,Muted),Badge(item.Location)).Gap(0,0,0,9),Note(Locale.T("数量设为 1 至 99。批量补充只会增加不足的数量，不删除物品。")+(!Live?Locale.T("新增素材使用空记录和独立库存序号，建议先导出副本。"):"")));
            }
            else
            {
                var stats=Tiles(2);
                for(int i=0;i<item.Percent.Length;i++)
                {
                    int pct=item.Percent[i];if(pct==0)continue;
                    stats.Add(Pair(Txt(Catalog.Stats[i],13,Muted),Txt(pct.ToString("+0;-0;0")+"%",14,pct>0?Green:Accent,true)).Gap(0,3,18,8));
                }
                details.Add(Subtitle(Locale.T("装备加成")).Gap(0,0,0,9),stats);
                if(!Live)details.Add(Rule(),Wrap(Quick(Locale.T("增加 1 件"),Locale.T("新增 ")+item.Name,g=>g.AddEquipment(item.Id,1),"dark").Gap(0,0,8,4),
                    Quick(Locale.T("增加 4 件"),Locale.T("新增 ")+item.Name+" × 4",g=>g.AddEquipment(item.Id,4)).Gap(0,0,0,4)));
                else details.Add(Info(Locale.T("实时模式仅查看装备。请在离线模式中新增或换装。")).Gap(0,12));
                var entries=d.Entries(item.Kind).Where(x=>x.Id==item.Id).ToArray();
                if(entries.Any())
                {
                    details.Add(Rule(),Subtitle(Locale.T("库存归属")).Gap(0,0,0,8));
                    foreach(var entry in entries)details.Add(Pair(Txt(Locale.T("序号 ")+entry.Serial,12,Muted),Txt(entry.Holder,13,entry.Used?Green:Muted,true)).Gap(0,0,0,6));
                }
                details.Add(Rule(12),Note(Catalog.Slots[item.Kind]+Locale.T("栏已用 ")+d.N(Bag+BagSize*item.Kind+4)+Locale.T(" / 300。新增装备后，可在育成角色的装备栏中选择。")),
                    ButtonFor(Locale.T("前往育成角色  →"),()=>Jump(Tab.People),"link").Gap(0,7));
            }
            var content=Col(Box(details));
            if(!mat)content.Add(Recipe(item).Gap(0,12));
            if(!mat && !Live)content.Add(Info(Locale.T("新增与换装属于实验功能。添加操作保留已持有的装备，批量补齐不会重复添加足量的种类。"),true).Gap(0,12));
            return Pair(index,Scroll(content),-1.1,-1);
        }
    }
}