using System;
using System.Collections.Generic;
namespace GameFoundation.Core
{
    // Maps a redacted authority snapshot to the existing renderer's local/rival slots.
    // It neither advances rules nor restores any private opponent fields.
    public static class ServantsOnlineProjection
    {
        public static Dictionary<string,object> Build(Dictionary<string,object> frame,IReadOnlyList<SeasonConfig> seasons)
        {
            var game=(Dictionary<string,object>)frame["game"];
            var source=(Dictionary<string,object>)game["state"];
            var state=new Dictionary<string,object>(source);
            string seat=(string)frame["you"],other=seat=="black"?"white":"black";
            var racers=(Dictionary<string,object>)source["racers"];
            var me=new Dictionary<string,object>((Dictionary<string,object>)racers[seat]);
            var rival=new Dictionary<string,object>((Dictionary<string,object>)racers[other]);
            state["racers"]=new Dictionary<string,object>{{"black",me},{"white",rival}};
            string winner=GuestRoomClient.Text(source,"winner");state["winner"]=winner==""?"":winner==seat?"black":"white";
            var boxes=new List<object>();int index=0;
            foreach(Dictionary<string,object>b in (List<object>)source["pickups"])
            {var copy=new Dictionary<string,object>(b);copy["id"]="online-box-"+index++;copy["ready_in"]=b["ready"];boxes.Add(copy);}state["pickups"]=boxes;
            var waters=new List<object>();index=0;
            foreach(Dictionary<string,object>w in (List<object>)source["water_sources"])
            {var copy=new Dictionary<string,object>(w);copy["id"]="online-water-"+index++;waters.Add(copy);}state["water_sources"]=waters;
            var traps=new List<object>();
            foreach(Dictionary<string,object>t in (List<object>)source["traps"])
            {var copy=new Dictionary<string,object>(t);copy["owner"]=Equals(t["owner"],seat)?"black":"white";if(!copy.ContainsKey("landing"))copy["landing"]=false;traps.Add(copy);}state["traps"]=traps;
            // The existing deployed authority has no floor gimmicks. Do not draw local-only zones.
            state["zones"]=new List<object>();
            double x=Convert.ToDouble(me["x"]);string region=seasons[0].Id;foreach(var season in seasons)if(x>=season.From)region=season.Id;state["season"]=region;
            return state;
        }
        public static List<PickupTrackBox> Boxes(Dictionary<string,object> state)
        {
            var list=new List<PickupTrackBox>();foreach(Dictionary<string,object>b in (List<object>)state["pickups"])
                list.Add(new PickupTrackBox{Id=(string)b["id"],X=Convert.ToDouble(b["x"]),Y=Convert.ToDouble(b["y"])});return list;
        }
        public static List<WaterSourceState> Waters(Dictionary<string,object> state)
        {
            var list=new List<WaterSourceState>();foreach(Dictionary<string,object>w in (List<object>)state["water_sources"])
                list.Add(new WaterSourceState{Id=(string)w["id"],X=Convert.ToDouble(w["x"]),Y=Convert.ToDouble(w["y"])});return list;
        }
    }
}
