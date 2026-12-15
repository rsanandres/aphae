extends Node2D
## Functional test harness for the voice pipeline (roadmap D1).
##
## Covers: lint coverage across all five JSON domains (confessional,
## conversation, secrets, goals, quirks), per-session no-repeat draw and clean
## cycle reset without back-to-back repeats, multi-bucket draws, exclude lists,
## structured entry draws (secrets), session reset, and end-to-end heuristic
## draws across every ConversationInstance / ConfessionalDirector /
## SecretManager / PersonalityGenerator / GoalManager pool.
##
## Run: godot --headless --path . --audio-driver Dummy res://scenes/main/dialogue_test.tscn

var _results: Array[String] = []
var _world: Node2D


func _ready() -> void:
	ProducerEconomy.meta_persistence_enabled = false
	SaveManager.episode_snapshots_enabled = false
	TimeManager.is_paused = true
	SaveManager._last_auto_save_day = 999999
	for definition in EventManager.get_available_events():
		definition.probability = 0.0
	ArcManager.auto_start_enabled = false
	GoalManager.auto_enabled = false
	SecretManager.auto_assign_enabled = false
	SecretManager.auto_admit_enabled = false
	WhodunitDirector.auto_enabled = false
	ImpactLog.auto_enabled = false
	SynergyManager.auto_enabled = false
	AchievementManager.persistence_enabled = false
	LLMManager._preferred_backend = "heuristic"
	LLMManager._update_active_backend()
	_build_world()
	await get_tree().create_timer(0.2).timeout
	_run()
	_report()
	get_tree().quit()


func _build_world() -> void:
	_world = Node2D.new()
	_world.add_to_group("world")
	_world.set_script(load("res://scenes/world/office.gd"))
	var objects_node := Node2D.new()
	objects_node.name = "Objects"
	_world.add_child(objects_node)
	var agents_node := Node2D.new()
	agents_node.name = "Agents"
	_world.add_child(agents_node)
	add_child(_world)


func _run() -> void:
	_test_lint_all_domains()
	_test_no_repeat_cycle()
	_test_multi_bucket_no_repeat()
	_test_exclude_and_reset()
	_test_secrets_pool()
	_test_goals_and_quirks_pools()
	_test_conversation_pools()
	_test_confessional_no_repeat()


func _test_lint_all_domains() -> void:
	var c_holes := DialoguePools.lint("confessional", ConfessionalDirector.POOL_EXPECTATIONS,
		ConfessionalDirector.ALLOWED_TOKENS)
	_check("confessional pool passes lint", c_holes.is_empty())

	var conv_holes := DialoguePools.lint("conversation", ConversationInstance.POOL_EXPECTATIONS,
		ConversationInstance.ALLOWED_TOKENS)
	_check("conversation pool passes lint", conv_holes.is_empty())

	var sec_holes := DialoguePools.lint("secrets", SecretManager.POOL_EXPECTATIONS)
	_check("secrets pool passes lint", sec_holes.is_empty())

	var goal_holes := DialoguePools.lint("goals", PersonalityGenerator.GOALS_POOL_EXPECTATIONS)
	_check("goals pool passes lint", goal_holes.is_empty())

	var quirk_holes := DialoguePools.lint("quirks", PersonalityGenerator.QUIRKS_POOL_EXPECTATIONS)
	_check("quirks pool passes lint", quirk_holes.is_empty())

	var bad_holes := DialoguePools.lint("nonexistent_domain", {"x": {"base": 1}})
	_check("lint catches missing domain", not bad_holes.is_empty())


func _test_no_repeat_cycle() -> void:
	DialoguePools.reset_session()
	var pool_size := DialoguePools.fill("conversation", "deflect", "base").size()
	_check("deflect pool has expected depth", pool_size >= 4)

	var seen: Dictionary = {}
	var last_line := ""
	for i in range(pool_size):
		var line := DialoguePools.draw("conversation", "deflect", "base")
		seen[line] = true
		last_line = line
	_check("no line repeats before pool exhaustion", seen.size() == pool_size)

	# Drawing once more after exhaustion resets cleanly and avoids immediate repeat.
	var next_line := DialoguePools.draw("conversation", "deflect", "base")
	_check("post-exhaustion draw is non-empty", next_line != "")
	_check("post-exhaustion draw does not repeat the previous line", next_line != last_line)

	# Rest of second cycle visits every remaining line without repeating.
	var seen_second: Dictionary = {next_line: true}
	for i in range(pool_size - 1):
		seen_second[DialoguePools.draw("conversation", "deflect", "base")] = true
	_check("second cycle covers the full pool without repeats", seen_second.size() == pool_size)


func _test_multi_bucket_no_repeat() -> void:
	DialoguePools.reset_session()
	var tokens := {"listener": "Bob", "greeting": "Morning", "time": "09:00"}
	var base_count := DialoguePools.fill("conversation", "neutral", "base", tokens).size()
	var late_count := DialoguePools.fill("conversation", "neutral", "late", tokens).size()
	var total := base_count + late_count

	# Exhaust base + late together across varying listeners/times: templates must
	# still cycle cleanly even though rendered tokens change every draw.
	var first_pass: Array[String] = []
	for i in range(total):
		var t := {"listener": "Peer_%d" % i, "greeting": "Morning", "time": "09:%02d" % i}
		var line := DialoguePools.draw_buckets("conversation", "neutral", ["base", "late"], t)
		first_pass.append(line)
	_check("multi-bucket draw produces a line on every turn",
		first_pass.size() == total and not ("" in first_pass))

	# Exhausting neutral/base alone should not clear neutral/late.
	DialoguePools.reset_session()
	for i in range(base_count):
		DialoguePools.draw_buckets("conversation", "neutral", ["base"], tokens)
	var late_seen: Dictionary = {}
	for i in range(late_count):
		late_seen[DialoguePools.draw_buckets("conversation", "neutral", ["base", "late"], tokens)] = true
	var late_lines := DialoguePools.fill("conversation", "neutral", "late", tokens)
	var all_late := true
	for line: String in late_seen.keys():
		if line not in late_lines:
			all_late = false
	_check("unused late bucket lines are drawn before resetting exhausted base",
		late_seen.size() == late_count and all_late)


func _test_exclude_and_reset() -> void:
	DialoguePools.reset_session()
	var all_goals := DialoguePools.fill("goals", "goal", "base")
	var exclude: Array[String] = all_goals.slice(0, all_goals.size() - 1)
	var expected_only := all_goals[all_goals.size() - 1]
	var drawn := DialoguePools.draw("goals", "goal", "base", {}, null, exclude)
	_check("exclude list leaves only the unexcluded item", drawn == expected_only)
	_check("excluding every item returns empty string",
		DialoguePools.draw("goals", "goal", "base", {}, null, all_goals) == "")


func _test_secrets_pool() -> void:
	DialoguePools.reset_session()
	var all_entries := DialoguePools.entries("secrets", "solo", "base")
	_check("secrets pool loaded from JSON", all_entries.size() >= 8)

	var ids: Dictionary = {}
	for i in range(all_entries.size()):
		var entry := DialoguePools.draw_entry("secrets", "solo", "base")
		ids[str(entry.get("id", ""))] = true
	_check("draw_entry returns every secret once before repeating", ids.size() == all_entries.size())

	# SecretManager integration: random assignment uses no-repeat, explicit lookup works.
	DialoguePools.reset_session()
	SecretManager._secrets.clear()
	var agents: Array[Node2D] = []
	for i in range(all_entries.size()):
		agents.append(AgentManager.spawn_procedural_agent(Vector2(40 + i * 20, 60)))
	var assigned_ids: Dictionary = {}
	for a: Node2D in agents:
		var s: SecretState = SecretManager.assign_secret(a)
		if s != null:
			assigned_ids[s.id] = true
	_check("SecretManager assigns distinct secrets across a cast", assigned_ids.size() == all_entries.size())

	SecretManager._secrets.clear()
	var explicit := SecretManager.assign_secret(agents[0], "job_hunt")
	_check("explicit secret lookup by id still works",
		explicit != null and explicit.id == "job_hunt" and "interviewing" in explicit.text)
	_check("unknown secret id still returns null",
		SecretManager.assign_secret(agents[1], "not_a_real_secret") == null)


func _test_goals_and_quirks_pools() -> void:
	DialoguePools.reset_session()
	var all_goals := DialoguePools.fill("goals", "goal", "base")
	var all_quirks := DialoguePools.fill("quirks", "quirk", "base")
	_check("goals pool loaded from JSON", all_goals.size() >= 15)
	_check("quirks pool loaded from JSON", all_quirks.size() >= 20)

	var seen_goals: Dictionary = {}
	var seen_quirks: Dictionary = {}
	var dup_within_agent := false
	for i in range(6):
		var p := PersonalityGenerator.generate_heuristic(100 + i)
		if p.goals.size() == 2 and p.goals[0] == p.goals[1]:
			dup_within_agent = true
		if p.quirks.size() == 2 and p.quirks[0] == p.quirks[1]:
			dup_within_agent = true
		for g: String in p.goals:
			seen_goals[g] = true
		for q: String in p.quirks:
			seen_quirks[q] = true
	_check("procedural cast members never get duplicate goals or quirks", not dup_within_agent)
	_check("procedural cast draws diverse goals from JSON", seen_goals.size() >= 6)
	_check("procedural cast draws diverse quirks from JSON", seen_quirks.size() >= 6)

	# GoalManager refill pulls from goals.json and skips existing goals.
	var agent := AgentManager.agents[0]
	GoalManager._goals.erase(agent.agent_name)
	agent.personality.goals = [all_goals[0], all_goals[1]] as Array[String]
	GoalManager.assign_for(agent)
	var first_goal: GoalState = GoalManager.get_goals(agent.agent_name)[0]
	first_goal.status = GoalState.Status.ACHIEVED
	GoalManager._refill(agent.agent_name)
	var after_goals := GoalManager.get_goals(agent.agent_name)
	_check("GoalManager refill adds a fresh goal from JSON",
		after_goals.size() == 3 and after_goals[2].text != all_goals[0] and after_goals[2].text != all_goals[1])


func _test_conversation_pools() -> void:
	DialoguePools.reset_session()
	var a: Node2D = AgentManager.agents[0]
	var b: Node2D = AgentManager.agents[1]
	SecretManager._secrets.clear()
	a.personality.goals = ["finish a secret personal project"] as Array[String]
	a.personality.quirks = ["talks to plants"] as Array[String]
	b.personality.quirks = ["collects office supplies"] as Array[String]

	var convo := ConversationInstance.new()
	add_child(convo)
	convo.agent_a = a
	convo.agent_b = b

	# Confession turn 0 (confess), turn 1 accepted (accept), turn 1 rejected (reject)
	convo._is_confession = true
	convo._current_turn = 0
	var confess_line := convo._heuristic_line(a, b)
	_check("confess line draws cleanly with no raw tokens",
		confess_line != "" and convo._line_kind == "confess" and not ("{" in confess_line))

	var rel_ab: RelationshipEntry = a.relationships.get_relationship(b.agent_name)
	rel_ab.romantic_interest = 60.0
	convo._current_turn = 1
	var accept_line := convo._heuristic_line(a, b)
	_check("accept line draws cleanly with no raw tokens",
		accept_line != "" and convo._line_kind == "accept" and not ("{" in accept_line))

	rel_ab.romantic_interest = 10.0
	var reject_line := convo._heuristic_line(a, b)
	_check("reject line draws cleanly with no raw tokens",
		reject_line != "" and convo._line_kind == "reject" and not ("{" in reject_line))

	# Memory-driven line with and without emotion
	convo._is_confession = false
	var mem := MemoryEntry.new()
	mem.type = MemoryEntry.MemoryType.OBSERVATION
	mem.description = "%s used the coffee machine." % a.agent_name
	mem.emotion = "happy"
	var tokens := {"speaker": a.agent_name, "listener": b.agent_name}
	var mem_line := convo._memory_driven_line(a.agent_name, mem, tokens)
	_check("memory line interpolates cleanly",
		mem_line != "" and "that time I used the coffee machine" in mem_line and not ("{" in mem_line))

	# Every dominant trait bucket
	var traits_ok := true
	for trait_name: String in ["openness", "conscientiousness", "extraversion", "agreeableness", "neuroticism"]:
		a.personality.openness = 0.2
		a.personality.conscientiousness = 0.2
		a.personality.extraversion = 0.2
		a.personality.agreeableness = 0.2
		a.personality.neuroticism = 0.2
		a.personality.set(trait_name, 0.9)
		var t_line := convo._personality_driven_line(a, tokens)
		if t_line == "" or "{" in t_line:
			traits_ok = false
	_check("all five trait buckets draw cleanly", traits_ok)

	# Need, romantic, positive, negative, neutral pools draw with zero unresolved tokens
	var all_tokens := {
		"speaker": a.agent_name, "listener": b.agent_name,
		"quirk": "talks to plants", "goal": "finish a secret personal project",
		"l_quirk": "collects office supplies", "greeting": "Morning",
		"time": "09:00", "deceased": "Clara",
	}
	var direct_ok := true
	for spec in [
		["probe", "base"], ["deflect", "base"], ["mourning", "base"],
		["need", "tired"], ["need", "hungry"], ["need", "stressed"],
		["romantic", "base"], ["romantic", "late"],
		["positive", "base"], ["negative", "base"],
		["neutral", "base"], ["neutral", "late"],
	]:
		var drawn := DialoguePools.draw("conversation", str(spec[0]), str(spec[1]), all_tokens)
		if drawn == "" or "{" in drawn:
			direct_ok = false
	_check("every conversation bucket interpolates cleanly", direct_ok)

	# Direct _heuristic_line exercise for romantic and neutral (daytime and late)
	var saved_minutes: float = TimeManager.game_minutes
	a.memory.memories.clear()
	a.personality.openness = 0.0
	a.personality.conscientiousness = 0.0
	a.personality.extraversion = 0.0
	a.personality.agreeableness = 0.0
	a.personality.neuroticism = 0.0
	a.needs.set_value(NeedType.Type.ENERGY, 90.0)
	a.needs.set_value(NeedType.Type.HUNGER, 90.0)
	a.needs.set_value(NeedType.Type.PRODUCTIVITY, 90.0)
	rel_ab.romantic_interest = 0.0
	rel_ab.relationship_status = RelationshipEntry.Status.NONE
	rel_ab.affinity = 0.0
	TimeManager.game_minutes = 22.0 * 60.0  # 22:00 (is_late = true)
	var late_neutral := convo._heuristic_line(a, b)
	_check("late neutral _heuristic_line draws cleanly",
		late_neutral != "" and convo._line_kind == "neutral" and not ("{" in late_neutral))
	rel_ab.romantic_interest = 60.0
	var late_romantic := convo._heuristic_line(a, b)
	_check("late romantic _heuristic_line draws cleanly",
		late_romantic != "" and convo._line_kind == "romantic" and not ("{" in late_romantic))
	TimeManager.game_minutes = saved_minutes

	convo.queue_free()


func _test_confessional_no_repeat() -> void:
	DialoguePools.reset_session()
	var speaker: Node2D = AgentManager.agents[0]
	# Force mid-range personality -> base (5) + even (1) = 6 drama lines.
	speaker.personality.agreeableness = 0.5
	speaker.personality.neuroticism = 0.5
	speaker.personality.extraversion = 0.5
	var seen: Dictionary = {}
	for i in range(6):
		seen[ConfessionalDirector._heuristic_line("drama", speaker)] = true
	_check("confessional heuristic draw exhausts all 6 eligible drama lines before repeating",
		seen.size() == 6)


func _check(test_name: String, ok: bool) -> void:
	_results.append("%s  %s" % ["PASS" if ok else "FAIL", test_name])
	print("  %s  %s" % ["PASS" if ok else "FAIL", test_name])


func _report() -> void:
	var passed := 0
	var failed := 0
	for r in _results:
		if r.begins_with("PASS"):
			passed += 1
		else:
			failed += 1
	print("=========================================")
	if passed + failed == 0:
		print("  NO ASSERTIONS RAN — treat this as a FAILURE")
	print("  %d passed, %d failed" % [passed, failed])
	print("=========================================")
