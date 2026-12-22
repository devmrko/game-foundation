using System;
using System.Collections.Generic;
using GameFoundation.Core;
namespace GameFoundation.Core.Tests
{
    internal static partial class Program
    {
        private static void RunRoomClientChecks()
        {
            var sent=new List<Dictionary<string,object>>();var room=new GuestRoomClient("oci",true){Outbound=sent.Add};
            room.Begin("join","frost");room.Opened();Check((string)sent[0]["code"]=="oci","room join uses server room code");
            room.Receive(new Dictionary<string,object>{{"type","welcome"},{"code","oci"},{"seat","white"},{"token","test-only-token"}});
            var f=RoomFrame(10,"playing");room.Receive(f);Check(room.Seat=="white"&&room.Round==3,"server assigns white seat and round");
            long heartbeat=room.Heartbeats;room.Receive(RoomFrame(10,"finished"));Check(room.Heartbeats==heartbeat+1&&room.Phase=="playing","idle sync counts as liveness without replacing equal snapshot");
            room.Receive(RoomFrame(9,"finished"));Check(room.Heartbeats==heartbeat+1,"old snapshots do not refresh liveness");Check(room.Sequence==10&&room.Phase=="playing","stale snapshot cannot replace newer play state");
            var impostor=RoomFrame(11,"finished");impostor["you"]="black";room.Receive(impostor);Check(room.Sequence==10,"other seat snapshot ignored");
            impostor["you"]="white";impostor["code"]="other";room.Receive(impostor);Check(room.Sequence==10,"other room snapshot ignored");
            int before=sent.Count;room.Input(72,1,0,true,false);Check(sent.Count==before+1&&(int)sent[sent.Count-1]["round"]==3,"online input carries authority round");
            ((Dictionary<string,object>)room.Players["black"])["connected"]=false;before=sent.Count;room.Input(73,1,0,false,false);Check(sent.Count==before,"no movement while peer disconnected");
            room.Leave();Check(room.HasRoom&&room.Leaving,"leave keeps credentials until ACK");room.Receive(new Dictionary<string,object>{{"type","left"}});Check(!room.HasRoom&&!room.Leaving,"ACK clears room credentials");
            room.Begin("create","listener");Check(room.Phase=="lobby","new room clears old playing phase");room.Closed();room.Tick(20);Check(!room.Busy,"connection failure permits explicit retry");
            room.Restore("oci","test-only-resume");room.Begin("resume","stout");room.Opened();Check((string)sent[sent.Count-1]["type"]=="resume","resume reuses credential without creating another room");
            room.Receive(new Dictionary<string,object>{{"type","error"},{"message","다시 참가할 방을 찾지 못했습니다."}});
            Check(room.HasRoom&&room.ResumeRejected&&!room.Connected,"server rejection preserves credential until explicit user reset");
            room.ClearRejectedResume();Check(!room.HasRoom&&!room.ResumeRejected,"explicit reset escapes expired room credential loop");
            var state=ServantsOnlineProjection.Build(RoomFrame(20,"finished"),SixServantsConfig.CreateDefault().Seasons);
            var racers=(Dictionary<string,object>)state["racers"];
            var me=(Dictionary<string,object>)racers["black"];var rival=(Dictionary<string,object>)racers["white"];
            Check(Convert.ToDouble(me["x"])==9100&&Convert.ToDouble(rival["x"])==8000,"white viewer sees self as local racer");
            Check((string)state["winner"]=="black","white authority winner maps to local victory");
            Check((string)state["season"]=="winter","online season follows actual local authority progress");
            Check((string)me["item"]=="shield"&&!rival.ContainsKey("item"),"redacted rival inventory stays absent");
            Check(Convert.ToInt32(me["last_seq"])==71,"resume keeps last accepted input sequence");
            var box=(Dictionary<string,object>)((List<object>)state["pickups"])[0];Check(Convert.ToDouble(box["ready_in"])==4,"authority pickup cooldown reaches renderer");
            Check(ServantsOnlineProjection.Boxes(state)[0].Id==(string)box["id"],"same pickup identity in rebuild and updates");
            var trap=(Dictionary<string,object>)((List<object>)state["traps"])[0];Check((string)trap["owner"]=="black","local trap owner maps with white seat");
            Check(trap.TryGetValue("landing",out var landing)&&landing.Equals(false),"authority ground trap without landing field renders safely");
            Check(((List<object>)state["zones"]).Count==0,"online view never invents local-only boost pads");
            var original=RoomFrame(21,"finished");ServantsOnlineProjection.Build(original,SixServantsConfig.CreateDefault().Seasons);
            var originalState=(Dictionary<string,object>)((Dictionary<string,object>)original["game"])["state"];
            Check((string)originalState["winner"]=="white"&&((Dictionary<string,object>)((List<object>)originalState["traps"])[0])["owner"].Equals("white"),"projection leaves authoritative snapshot unchanged");
        }
        private static Dictionary<string,object> RoomFrame(int seq,string phase)
        {
            var state=new Dictionary<string,object>{
                {"racers",new Dictionary<string,object>{
                    {"black",new Dictionary<string,object>{{"x",8000.0},{"y",-45.0},{"kind","stretch"},{"last_seq",44}}},
                    {"white",new Dictionary<string,object>{{"x",9100.0},{"y",45.0},{"kind","frost"},{"last_seq",71},{"item","shield"}}}}},
                {"winner","white"},
                {"pickups",new List<object>{new Dictionary<string,object>{{"x",650.0},{"y",-65.0},{"ready",4.0}}}},
                {"water_sources",new List<object>{new Dictionary<string,object>{{"x",400.0},{"y",0.0},{"available",true}}}},
                {"traps",new List<object>{new Dictionary<string,object>{{"id",1},{"owner","white"}}}}
            };
            return new Dictionary<string,object>{{"type","state"},{"code","oci"},{"you","white"},{"round",3},{"phase",phase},{"sequence",seq},
                {"players",new Dictionary<string,object>{{"black",new Dictionary<string,object>{{"connected",true}}},{"white",new Dictionary<string,object>{{"connected",true}}}}},
                {"game",new Dictionary<string,object>{{"state",state}}}};
        }
    }
}
