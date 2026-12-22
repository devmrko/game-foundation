extends SceneTree
## Controlled native collisions and timed item use; not human PvP win rates.
func _initialize() -> void:
	var report := {}
	for scenario in ["skills","sleep","shrink","water","boost","mixed","dense"]:
		report[scenario] = {}
		for kind in ["stretch","stout","listener","frost"]:
			var kit := GFServantsKit.new()
			kit.random.seed = 20261127
			kit.racers.black.kind = kind
			kit.started = true; kit.countdown = 0; kit.pickups.clear()
			var hit := 10.0; var reward := 12.0; var index := 0
			for tick in range(3600):
				if scenario in ["mixed","dense"] and kit.time >= reward:
					kit.racers.black.item = "boost" if int(reward/18)%2 == 0 else "shield"
					reward += 18
				if scenario == "boost" and kit.time >= reward:
					kit.racers.black.item = "boost"; reward = 9999
				kit.dispatch("black",{"type":"input","seq":tick,"x":1.0,"y":0.0,"skill":true,"item":kit.racers.black.item != ""})
				if scenario not in ["skills","boost"] and kit.time >= hit:
					var id: String = ["sleep","shrink","water"][index%3] if scenario in ["mixed","dense"] else scenario
					kit.traps.append({"id":10000+index,"owner":"white","x":kit.racers.black.x+35,"y":kit.racers.black.y,"item":id,"life":2.0,"armed":0.0})
					index += 1
					hit += (7 if scenario == "dense" else 14) if scenario in ["mixed","dense"] else 9999
				kit.advance(0.05)
				if kit.finished: break
			report[scenario][kind] = snappedf(kit.time,0.01) if kit.finished else -1
	print("EFFECT BALANCE ",JSON.stringify(report))
	var failures := 0
	for scenario in ["skills","mixed","dense"]:
		var values: Array = report[scenario].values()
		if float(values.min()) <= 0 or float(values.max())/float(values.min()) > 1.12:
			printerr("EFFECT BALANCE FAIL scenario spread exceeds12%: ",scenario); failures += 1
	quit(1 if failures else 0)
