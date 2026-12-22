extends SceneTree
## Deterministic diagnostic: same forward input and periodic skills, no opponent AI.
func _initialize() -> void:
	var report := {}
	var winter_times := {}
	for scenario in ["run","skills","debuffs"]:
		report[scenario] = {}
		for kind in ["stretch","stout","listener","frost"]:
			var kit := GFServantsKit.new(); kit.dispatch("black",{"type":"select","kind":kind})
			kit.dispatch("authority",{"type":"start"}); kit.advance(1); kit.advance(1); kit.advance(1)
			kit.pickups.clear(); var next_hit := 5.0
			var winter_seconds := 0.0
			for tick in range(int(kit.config.duration/0.05)+1):
				if scenario == "debuffs" and kit.time >= next_hit:
					GFCharacterRules.add_effect(kit.racers.black,kit.config.items.sleep,kit.config.characters[kind]); next_hit += 5
				if kit.season(kit.racers.black.x).id == "winter": winter_seconds += 0.05
				kit.dispatch("black",{"type":"input","seq":tick,"x":1.0,"y":0.0,"skill":scenario != "run","item":false})
				kit.advance(0.05)
				if kit.finished: break
			report[scenario][kind] = snappedf(kit.time,0.01) if kit.finished else -1
			if scenario == "skills": winter_times[kind] = snappedf(winter_seconds,0.01)
	print("BALANCE ",JSON.stringify(report))
	print("WINTER SECONDS ",JSON.stringify(winter_times))
	var failures := 0
	for scenario in ["run","skills"]:
		var times: Array = report[scenario].values()
		if float(times.min()) <= 0 or float(times.max())/float(times.min()) > 1.15:
			printerr("BALANCE FAIL completion-time spread exceeds 15% in ",scenario); failures += 1
		if float(times.min()) < 60 or float(times.max()) > 95:
			printerr("BALANCE FAIL completion time outside 60–95s in ",scenario); failures += 1
	if float(winter_times.values().min()) < 10:
		printerr("BALANCE FAIL winter ends before ten seconds of play"); failures += 1
	quit(1 if failures else 0)
