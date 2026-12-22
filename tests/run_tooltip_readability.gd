extends SceneTree
var failures := 0
func check(ok: bool, message: String) -> void:
 print("TOOLTIP ","OK " if ok else "FAIL ",message)
 if not ok: failures += 1
func luminance(color: Color) -> float:
 var linear := color.srgb_to_linear()
 return .2126*linear.r+.7152*linear.g+.0722*linear.b
func contrast(ink: Color, paper: Color) -> float:
 var a := luminance(ink); var b := luminance(paper)
 return (maxf(a,b)+.05)/(minf(a,b)+.05)
func verify(theme: Theme, caption: String) -> void:
 var background: StyleBoxFlat = theme.get_stylebox("panel","TooltipPanel")
 var ink := theme.get_color("font_color","TooltipLabel")
 check(background != null and is_equal_approx(background.bg_color.a,1),caption+" has an opaque tooltip background")
 check(contrast(ink,background.bg_color) >= 7,caption+" tooltip text contrast is at least 7:1")
 check(theme.get_font_size("font_size","TooltipLabel") >= 16,caption+" tooltip text stays legible at game size")
func _initialize() -> void: run.call_deferred()
func run() -> void:
 if not "--consumer" in OS.get_cmdline_user_args(): verify(GFMobileTheme.create(),"Foundation")
 var game := GFChessCoachWorkbench.new(); root.add_child(game)
 await process_frame
 verify(game.theme,"Chess game consuming the pinned SDK")
 print("TOOLTIP FAILURES: ",failures)
 quit(1 if failures else 0)
