using System;
using System.IO;
using System.Linq;
using static V3Studio.GameData;

namespace V3Studio
{
    internal static partial class Verifier
    {
        private static void CheckSavedHand(string dir)
        {
            var empty=Fixture();
            var session=new EditSession(empty);
            Ok(empty.ValidHand && !empty.OccupiedHand().Any() && empty.NextHandSlot==0,"offline no cards");
            foreach(int id in Enumerable.Range(0,16))
            {
                var next=empty.Copy();
                next.AddHand(id);
                var changed=Changes.Fields(empty,next);
                Ok(next.HandId(0)==id && next.HandState(0)==1 && next.NextHandSlot==1,"add card "+id);
                Ok(changed.Select(v=>v.Offset).SequenceEqual(new[]{Hand,HandStates}),"only type and presence "+id);
                var row=Changes.Report(empty,next).Single();
                Ok(row.Before=="空位" && row.After==Catalog.BoardCards[id],"preview card "+id);
            }
            foreach(int invalid in new[]{-1,16,int.MaxValue})Reject(()=>session.Apply("invalid",g=>g.AddHand(invalid)),"unknown hand type");
            Ok(!session.Dirty && !session.CanUndo,"bad additions leave no draft");
            session.Apply("three",g=>{g.AddHand(11);g.AddHand(12);g.AddHand(14);});
            var original=session.Current;
            session.Apply("two more",g=>{g.AddHand(14);g.AddHand(0);});
            var five=session.Current;
            Ok(five.OccupiedHand().Select(five.HandId).SequenceEqual(new[]{11,12,14,14,0}) && five.NextHandSlot==-1,
                "five cards including a duplicate and zero");
            Reject(()=>session.Apply("sixth",g=>g.AddHand(15)),"hand cap");
            Ok(session.Current==five && session.Last=="two more","no partial edit on overflow");
            session.Undo();Ok(session.Current==original && session.Current.NextHandSlot==3,"undo two new cards");
            session.Redo();Ok(session.Current==five,"redo new cards");
            session.Apply("replace",g=>g.ChangeHand(1,8));
            Ok(session.Current.HandId(1)==8 && session.Current.OccupiedHand().Count()==5,"replace at cap");
            string output=Path.Combine(dir,"hand-test.dat");
            SaveFiles.Export(output,session.Current);
            var file=SaveFiles.Open(output);
            Ok(Changes.Equal(file.Data,session.Current.Data) && file.OccupiedHand().Count()==5,"suspended hand export and reopen");
            Ok(empty.ValidHand && !empty.OccupiedHand().Any(),"no mutation of source file data");
            var copy=empty.Copy();
            copy.Data[BoardFlag]=0;
            Reject(()=>copy.AddHand(1),"no hand for inactive board");
            void Put(GameData d,int offset,int value)=>Buffer.BlockCopy(BitConverter.GetBytes(value),0,d.Data,offset,4);
            void Forge(string reason,GameData before,Action<GameData> edit)=>Reject(()=>new EditSession(before).Apply("forged",edit),reason);
            Forge("ID alone",empty,g=>Put(g,Hand,2));
            Forge("offline bytes past hand",original,g=>Put(g,LiveEffects,g.N(LiveEffects)^1));
            Reject(()=>original.Copy().RepairHand(),"no live repair in a save");
            Forge("state alone",empty,g=>Put(g,HandStates,1));
            Forge("no sparse manual addition",empty,g=>{Put(g,Hand+4,1);Put(g,HandStates+4,1);});
            Forge("no reserved addition",empty,g=>{Put(g,Hand,1);Put(g,HandStates,2);});
            Forge("no converting held into reserved",original,g=>Put(g,HandStates,2));
            Forge("no clearing an existing card",original,g=>{Put(g,Hand,-1);Put(g,HandStates,0);});
            Forge("no bypassing limit",five,g=>{Put(g,Hand+20,15);Put(g,HandStates+20,1);});
            var reserved=empty.Copy();Put(reserved,Hand,14);Put(reserved,HandStates,2);
            var addition=reserved.Copy();addition.AddHand(8);
            Ok(addition.OccupiedHand().Single()==1 && addition.HandId(0)==14 && addition.HandState(0)==2
                && Changes.Fields(reserved,addition).Count==2,"reserve and skip first record");
            Forge("reserved to held",reserved,g=>Put(g,HandStates,1));
            Put(reserved,HandStates,3);
            Reject(()=>reserved.AddHand(0),"do not occupy transient card");
            Console.WriteLine("Offline hand tests passed: 16 card types, 5-card limit, duplicate, export, preview, undo and malformed records.");
        }

        private static void CheckLiveHand(GameLink link,Action<string> command)
        {
            command("empty-hand");
            var empty=link.Snapshot();
            Ok(empty.ValidHand && empty.NextHandSlot==0,"live empty hand available");
            foreach(int id in Enumerable.Range(0,16))
            {
                var next=empty.Copy();next.AddHand(id);
                var now=link.Apply(empty,next);
                command("check-cards");
                Ok(now.HandId(0)==id && now.HandState(0)==1 && now.NextHandSlot==1,"live card effect "+id);
                var row=link.RevertPreview().Single();
                Ok(row.Before==Catalog.BoardCards[id] && row.After=="空位","undo preview "+id);
                Ok(GameLink.Equivalent(link.Revert(),empty),"restore empty record "+id);
                command("check-cards");
            }
            // A correct addition does not prove replacements work. Cover every
            // directed pair, including equal event types with a different distance.
            int pairs=0;
            for(int from=0;from<16;from++)
            {
                command("empty-hand");
                var draft=empty.Copy();draft.AddHand(from);
                var one=link.Apply(empty,draft);
                for(int to=0;to<16;to++)
                {
                    var next=one.Copy();next.ChangeHand(0,to);
                    if(from==to)
                    {
                        Ok(Changes.Fields(one,next).Count==0 && Changes.Report(one,next).Count==0,"unchanged card "+to);
                        continue;
                    }
                    var swapped=link.Apply(one,next);
                    command("check-cards");
                    Ok(swapped.HandId(0)==to && swapped.HandEffect(0)==to && swapped.HandState(0)==1,
                        "replace and verify definition "+from+" to "+to);
                    Ok(GameLink.Equivalent(link.Revert(),one),"restore original effect "+from+" after "+to);
                    pairs++;
                }
            }
            Ok(pairs==240,"all distinct face replacements");
            Console.WriteLine("All 240 directed card replacements and their reversions passed.");
            command("three-cards");
            var three=link.Snapshot();
            Ok(three.OccupiedHand().Select(three.HandId).SequenceEqual(new[]{11,12,14}),"three-card screenshot");
            Reject(()=>new EditSession(three).Apply("unsafe",g=>g.Data[Hand]=6),"no live ID change without effect");
            Reject(()=>new EditSession(three).Apply("unsafe",g=>g.Data[LiveEffects]=6),"no forged effect");
            command("old-change");command("old-passive");command("old-effects");
            var wrong=link.Snapshot();
            Ok(wrong.ValidHand && wrong.EffectMismatch(0) && wrong.HandId(0)==6 && wrong.HandEffect(0)==11 &&
                wrong.EffectMismatch(2) && wrong.HandId(2)==8 && wrong.HandEffect(2)==14,"detect two v1.4 ID-only changes");
            var patch=new EditSession(wrong);
            Ok(patch.Apply("repair",g=>g.RepairHand()) && patch.Dirty,"repair only in draft");
            command("old-effects");
            var plan=Changes.Report(wrong,patch.Current);
            Ok(plan.Count==2 && plan[0].Before.Contains("跳高") && plan[0].After=="6 进" &&
                plan[1].Before.Contains("成功") && plan[1].After=="希望","preview actual old effects");
            patch.Undo();Ok(!patch.Dirty && patch.Current.EffectMismatch(0),"undo repair draft");patch.Redo();
            link.SimulatedFailureAfter=1;
            Reject(()=>link.Apply(wrong,patch.Current),"interrupted repair");
            command("old-effects");
            link.SimulatedFailureAfter=-1;
            var fixedHand=link.Apply(wrong,patch.Current);command("check-cards");command("fixed-effects");
            Ok(fixedHand.HandId(0)==6 && fixedHand.HandId(2)==8 && !fixedHand.OccupiedHand().Any(fixedHand.EffectMismatch),
                "both action and passive effect fixed with original card IDs");
            Ok(GameLink.Equivalent(link.Revert(),wrong),"restore original game state including mismatched links");
            command("old-effects");
            var swap=wrong.Copy();swap.ChangeHand(0,2);
            var sw=link.Apply(wrong,swap);
            Ok(sw.HandEffect(0)==2 && !sw.EffectMismatch(0) && sw.EffectMismatch(2),"other cards are never silently repaired");
            link.Revert();
            command("effect-shift");
            Ok(!GameLink.Equivalent(link.Snapshot(),wrong),"changed effect alone invalidates the snapshot");
            Reject(()=>link.Apply(wrong,patch.Current),"stale effect-only repair");
            command("six-drawn");
            var six=link.Snapshot();
            Ok(six.HasBoard && six.ResolvingDraw && !six.ValidHand,"drawing six waits for selection");
            Reject(()=>six.AddHand(4),"no adding during discard");
            command("three-cards");
            Ok(GameLink.Equivalent(link.Snapshot(),three),"normal hand after resolving draw");
            var wanted=three.Copy();
            wanted.AddHand(8);wanted.AddHand(14);wanted.ChangeHand(0,15);wanted.SetShards(0,321);
            Ok(Changes.Fields(three,wanted).Count==9 && Changes.Report(three,wanted).Count==4,"group paired fields into one card preview");
            foreach(int i in new[]{1,2,3,4})
            {
                link.SimulatedFailureAfter=i;
                Reject(()=>link.Apply(three,wanted),"interrupt live addition "+i);
                command("check-cards");
                Ok(GameLink.Equivalent(three,link.Snapshot()),"full rollback of mixed card change "+i);
            }
            link.SimulatedFailureAfter=-1;
            var five=link.Apply(three,wanted);command("check-cards");
            Ok(GameLink.Equivalent(wanted,five) && five.NextHandSlot==-1 && five.OccupiedHand().Count()==5,"live filled hand");
            Reject(()=>five.Copy().AddHand(4),"sixth card in real-time mode");
            link.SimulatedFailureAfter=3;
            Reject(()=>link.Revert(),"interrupt card undo");
            Ok(GameLink.Equivalent(five,link.Snapshot()) && link.CanRevert,"card undo failure rolls back to full hand");
            link.SimulatedFailureAfter=-1;
            Ok(GameLink.Equivalent(three,link.Revert()),"restore original three");
            command("check-cards");
            command("draw-card");
            Reject(()=>link.Apply(three,wanted),"cannot apply old draft after game drew a card");
            Ok(link.Snapshot().HandId(3)==13,"do not overwrite card drawn by game");
            foreach(string op in new[]{"card-alias","bad-card-link","nil-card-link","bad-definition","bad-steps","pending-card","deck-loading"})
            {
                command("three-cards");command(op);
                var invalid=link.Snapshot();
                Ok(invalid.HasBoard && !invalid.ValidHand && invalid.NextHandSlot==-1,"disable hand only for "+op);
                Reject(()=>invalid.AddHand(7),"invalid deck "+op);
                Reject(()=>link.Apply(three,wanted),"changed deck "+op);
            }
            command("deck");
            var split=link.Snapshot();var edit=split.Copy();
            edit.AddHand(2);edit.AddHand(0);edit.AddHand(7);edit.AddHand(1);
            var result=link.Apply(split,edit);
            Ok(result.OccupiedHand().SequenceEqual(new[]{0,1,2,3,5}) && result.HandState(4)==2 && result.HandId(4)==7,
                "additions skip both existing and reserved slots");
            command("check-cards");command("verifyshadow");
            Ok(GameLink.Equivalent(split,link.Revert()),"restore sparse backing slots");
            command("check-cards");command("empty-hand");
            Console.WriteLine("Live hand tests passed: independent process, effect links, complete rollback, stale data and reserved slots.");
        }
    }
}
