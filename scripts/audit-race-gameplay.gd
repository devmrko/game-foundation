extends SceneTree
## Repeatable policy comparisons, not human win rates or a fun score.
const KINDS = ["stretch","stout","listener","frost"]
func _initialize() -> void:
	var box_report := simultaneous_boxes()
	if "--box-only" in OS.get_cmdline_user_args():
		print("SIMULTANEOUS BOX AUDIT ",JSON.stringify(box_report)); quit(); return
	var report := {"mirror":{},"ability_seconds":{},"rear_attack":{},"lane_seconds":{}}
	report.simultaneous_boxes = box_report
	for kind in KINDS:
		var wins := {"black":0,"white":0,"draw":0}
		for seed_value in range(4):
			var kit := race(kind,kind,seed_value)
			for tick in range(2000):
				for seat in kit.SEATS:
					kit.dispatch(seat,command(tick,kit.racers[seat],true,true,0.0))
				kit.advance(0.1)
				if kit.finished: break
			wins[kit.winner if kit.winner != "" else "draw"] += 1
		report.mirror[kind] = wins
		var variants := {}
		for mode in ["run","skill","center-items","side-items"]:
			var kit := race(kind,"stout",20261127)
			kit.racers.white.x = 0
			for tick in range(2000):
				kit.dispatch("black",command(tick,kit.racers.black,mode != "run",mode.ends_with("items"),-92.0 if mode == "side-items" else 0.0))
				kit.advance(0.1)
				if kit.finished: break
			variants[mode] = snappedf(kit.time,0.01)
		report.ability_seconds[kind] = {"run":variants.run,"skill":variants.skill}
		report.lane_seconds[kind] = {"center":variants["center-items"],"side":variants["side-items"]}
	for item_id in ["sleep","shrink","water"]:
		var kit := race("stretch","stretch",1)
		kit.pickups.clear()
		kit.racers.black.x = 5000; kit.racers.black.y = 0
		kit.racers.white.x = 5300; kit.racers.white.y = 0
		kit.racers.black.item = item_id
		kit.dispatch("black",command(0,kit.racers.black,false,true,0))
		var hit := false
		for tick in range(1,101):
			for seat in kit.SEATS: kit.dispatch(seat,command(tick,kit.racers[seat],false,false,0))
			kit.advance(0.1)
			hit = hit or not kit.racers.white.effects.is_empty()
		report.rear_attack[item_id] = {"leader_hit":hit,"gap":snappedf(kit.racers.white.x-kit.racers.black.x,0.01)}
	print("GAMEPLAY AUDIT ",JSON.stringify(report))
	quit()

func race(first: String, second: String, seed_value: int) -> GFServantsKit:
	var kit := GFServantsKit.new()
	kit.random.seed = seed_value
	for pickup in kit.pickups: pickup.loot = kit._draw_box_item()
	kit.racers.black.kind = first; kit.racers.white.kind = second
	kit.racers.black.y = 0; kit.racers.white.y = 0
	kit.started = true; kit.countdown = 0
	return kit

func simultaneous_boxes() -> Dictionary:
	var report := {}
	for swapped in [false,true]:
		for reverse_packets in [false,true]:
			var kit := race("stretch","stretch",1)
			var box: Dictionary = kit.pickups[1] # Central box: both lanes overlap it.
			for seat in kit.SEATS:
				kit.racers[seat].x = box.x
				kit.racers[seat].y = (-45.0 if seat == "black" else 45.0)*(-1.0 if swapped else 1.0)
			var order := ["white","black"] if reverse_packets else ["black","white"]
			for seat in order: kit.dispatch(seat,command(0,kit.racers[seat],false,false,kit.racers[seat].y))
			kit.advance(0.02)
			report[("swapped" if swapped else "original")+"/"+str(order[0])+"-packet-first"] = {"black_opening":kit.racers.black.opening>0,"white_opening":kit.racers.white.opening>0}
	return report

func command(seq: int, r: Dictionary, skills: bool, items: bool, target: float) -> Dictionary:
	return {"type":"input","seq":seq,"x":1.0,"y":clampf((target-r.y)/15.0,-1,1),"skill":skills,"item":items and r.item != ""}
