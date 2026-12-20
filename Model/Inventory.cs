using System;
using System.Collections.Generic;
using System.Linq;

namespace V3Studio
{
    internal sealed partial class GameData
    {
        internal sealed class BagEntry
        {
            internal int Offset, Id, Serial, Kind, Quantity, Owner;
            internal bool Used => Kind != 6 && Quantity != 0;
            internal string Holder => !Used ? Locale.T("未装备") : Catalog.Name(Owner >> 16) + " #" + ((Owner & 0xffff) + 1);
            public override string ToString() => Catalog.ItemName(Id) + (Serial >= 0 ? "  ·  " + Serial : "");
        }
        internal IEnumerable<BagEntry> Entries(int kind)
        {
            Range(kind,0,6,Locale.T("类别"));
            int b=Bag+BagSize*kind;
            int n=Range(N(b+4),0,300,Locale.T("物品栏数量"));
            for(int i=0;i<n;i++)
            {
                int o=b+8+20*i;
                yield return new BagEntry { Offset=o, Id=N(o), Serial=N(o+4), Kind=kind, Quantity=N(o+12), Owner=N(o+16) };
            }
        }
        internal IEnumerable<BagEntry> AllEntries() => Enumerable.Range(0,7).SelectMany(Entries);
        internal int CountItem(int id)
        {
            var item=Catalog.Items[id];
            return Entries(item.Kind).Where(x=>x.Id==id).Sum(x=>item.Kind==6?x.Quantity:1);
        }
        private void CheckBagForAddition()
        {
            Check(!Live, Locale.T("请使用离线模式新增物品。"));
            var serials=new HashSet<int>();
            var mats=new HashSet<int>();
            foreach(var entry in AllEntries())
            {
                Check(entry.Id>0 && entry.Serial>=0 && entry.Serial<N(NextItem) && serials.Add(entry.Serial),
                    Locale.T("发现非标准库存编号。已停止新增，不会覆盖物品。"));
                if(entry.Kind==6) Check(mats.Add(entry.Id), Locale.T("同一素材存在多个记录，已停止新增。"));
            }
        }
        private int AppendItem(Item item,int quantity)
        {
            int p=Bag+BagSize*item.Kind, n=N(p+4), serial=N(NextItem);
            Check(n>=0 && n<300, Catalog.Slots[item.Kind]+Locale.T("栏已满，最多 300 项。"));
            int off=p+8+20*n;
            Check(N(off)==0 && N(off+4)==-1 && N(off+8)==0 && N(off+12)==0 && N(off+16)==0,
                Locale.T("目标物品栏不是空栏，已停止添加。"));
            Check(serial>=0 && serial<0x3fffffff, Locale.T("库存编号超出范围。"));
            bool mat=item.Kind==6;
            Put(off,item.Id);Put(off+4,serial);Put(off+8,mat?0:1);
            Put(off+12,mat?quantity:0);Put(off+16,mat?0:-1);
            Put(p+4,n+1);Put(NextItem,serial+1);
            return serial;
        }
        internal void SetMaterial(int id,int quantity)
        {
            Check(Catalog.Items.TryGetValue(id,out var item) && item.Kind==6,Locale.T("未知素材。"));
            Range(quantity,1,99,Locale.T("素材数量"));
            var entry=Entries(6).SingleOrDefault(x=>x.Id==id);
            if(entry==null)
            {
                CheckBagForAddition();
                AppendItem(item,quantity);
            }
            else Put(entry.Offset+12,quantity);
        }
        internal void FillMaterials(bool addMissing,int quantity)
        {
            Range(quantity,1,99,Locale.T("素材数量"));
            if(addMissing) CheckBagForAddition();
            var entries=Entries(6).ToDictionary(e=>e.Id);
            foreach(Item item in Catalog.Items.Values.Where(x=>x.Kind==6).OrderBy(x=>x.Id))
            {
                if(entries.TryGetValue(item.Id,out BagEntry row))
                {
                    if(row.Quantity<quantity)Put(row.Offset+12,quantity);
                }
                else if(addMissing) AppendItem(item,quantity);
            }
        }
        internal void AddEquipment(int id, int count)
        {
            Check(Catalog.Items.TryGetValue(id,out var item) && item.Kind>=1 && item.Kind<=5,Locale.T("无法识别此装备。"));
            CheckBagForAddition();
            Range(count,1,4,Locale.T("件数"));
            for(int i=0;i<count;i++)AppendItem(item,1);
        }
        internal void CompleteSet(int[] ids,int copies)
        {
            CheckBagForAddition();
            Range(copies,1,4,Locale.T("套数"));
            foreach(int id in ids.Distinct())
            {
                Check(Catalog.Items.TryGetValue(id,out var item) && item.Kind!=6,Locale.T("装备编号无效。"));
                int count=CountItem(id);
                for(int i=count;i<copies;i++) AppendItem(item,1);
            }
        }
        internal void Equip(int at, int kind, int serial)
        {
            Check(!Live && at!=Student,Locale.T("只能在离线模式为已育成角色换装。"));
            Range(kind,1,5,Locale.T("装备部位"));
            int p=Master(at), delta=16+(kind-1)*8;
            Check(p>=Roster+3*Stride && p<Roster+162*Stride && Catalog.People.ContainsKey(N(p)),Locale.T("此队员无法匹配育成记录。"));
            int owner=(N(p)<<16)|N(p+12);
            int old=N(p+delta);
            if(serial==old) return;
            var bag=Entries(kind).ToList();
            var chosen=bag.SingleOrDefault(x=>x.Serial==serial);
            Check(serial==-1 || (chosen!=null && chosen.Quantity==0 && chosen.Owner==-1 &&
                Catalog.Items.TryGetValue(chosen.Id,out var item) && item.Kind==kind),
                Locale.T("目标装备已经被占用或找不到对应记录。"));
            if(old!=-1)
            {
                var prev=bag.SingleOrDefault(x=>x.Serial==old);
                Check(prev!=null && prev.Id==N(p+delta+4) && prev.Owner==owner && prev.Quantity==1,
                    Locale.T("原有装备的归属不一致，请先在游戏中卸下它。"));
                Put(prev.Offset+12,0);Put(prev.Offset+16,-1);
            }
            if(chosen!=null) { Put(chosen.Offset+12,1);Put(chosen.Offset+16,owner); }
            foreach(int pos in Mirrors(p))
            {
                Check(N(pos+delta)==old,Locale.T("队伍和角色库装备不同，请在游戏中重新编队。"));
                Put(pos+delta,serial); Put(pos+delta+4,chosen?.Id??0);
                HealRaw(pos);
            }
        }
    }
}