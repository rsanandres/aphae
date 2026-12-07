class_name ConversationInstance
extends Node
## Manages a single 2-agent conversation: turn-taking, LLM calls, speech bubbles.

signal conversation_finished(agent_a_name: String, agent_b_name: String)

var agent_a: Node2D  # initiator
var agent_b: Node2D
var _history: Array[Dictionary] = []  # [{speaker, line}]
var _current_turn: int = 0
var _max_turns: int = 4
var _is_confession: bool = false
var _waiting_for_response: bool = false
var _line_timer: float = 0.0
var _showing_line: bool = false
var _name_a: String = ""
var _name_b: String = ""
var _aborted: bool = false
## Which pool the line now being spoken came from ("negative", "probe",
## "deflect", "reject", ... or "llm"). Telemetry only: it rides out on
## EventBus.conversation_turn so the soak report can measure how much of
## the cast's talk is something other than agreement.
var _line_kind: String = ""


func start(a: Node2D, b: Node2D, confession: bool = false) -> void:
	agent_a = a
	agent_b = b
	# Held separately so the conversation can still clean up after itself
	# once one of these nodes no longer exists.
	_name_a = a.agent_name
	_name_b = b.agent_name
	_is_confession = confession
	_max_turns = 2 if confession else Config.CONVERSATION_TURNS
	# Both agents enter talking state
	agent_a.enter_talking_state(agent_b)
	agent_b.enter_talking_state(agent_a)
	EventBus.conversation_started.emit(agent_a.agent_name, agent_b.agent_name)
	# Start first turn
	_request_next_line()


func _participants_valid() -> bool:
	return is_instance_valid(agent_a) and is_instance_valid(agent_b)


func _abort() -> void:
	## Somebody died, departed, or was removed mid-conversation. Before this
	## existed the instance threw on its first dereference and never emitted
	## conversation_finished — so ConversationManager kept the survivor
	## flagged "in conversation" for the rest of the run (they could never
	## speak again), and AudioManager's murmur refcount never came back down.
	if _aborted:
		return
	_aborted = true
	for agent in [agent_a, agent_b]:
		if is_instance_valid(agent) and not agent.is_dead and agent.has_method("exit_talking_state"):
			agent.exit_talking_state()
	EventBus.conversation_ended.emit(_name_a, _name_b)
	conversation_finished.emit(_name_a, _name_b)
	queue_free()


func _process(delta: float) -> void:
	if _aborted:
		return
	if not _participants_valid():
		_abort()
		return
	if _showing_line:
		# Conversations advance on game time too — otherwise a chat that
		# takes 30 real seconds eats 30 game-minutes at 1x but 90 at 3x,
		# starving both agents of the day.
		_line_timer -= delta * TimeManager.current_speed
		if _line_timer <= 0.0:
			_showing_line = false
			_current_turn += 1
			if _current_turn >= _max_turns * 2:  # Each turn has 2 speakers
				_end_conversation()
			else:
				_request_next_line()


func _request_next_line() -> void:
	if _waiting_for_response:
		return
	var speaker := agent_a if _current_turn % 2 == 0 else agent_b
	var listener := agent_b if _current_turn % 2 == 0 else agent_a

	if not LLMManager.is_available:
		# Heuristic fallback — with one reroll if the exact line was already
		# said this conversation (a ~1-in-5 event that reads as a glitch).
		var line := _heuristic_line(speaker, listener)
		for entry in _history:
			if entry["line"] == line:
				line = _heuristic_line(speaker, listener)
				break
		_on_line_received(speaker, listener, line)
		return

	_waiting_for_response = true
	var template_name := "confession" if (_is_confession and _current_turn < 2) else "conversation"
	var history_text := _format_history()
	var rel: RelationshipEntry = speaker.relationships.get_relationship(listener.agent_name)

	var prompt := PromptBuilder.build(template_name, {
		"name": speaker.agent_name,
		"description": speaker.personality.description if speaker.personality else "",
		"personality": speaker.personality.get_personality_summary() if speaker.personality else "",
		"speech_style": speaker.personality.speech_style if speaker.personality else "",
		"other_name": listener.agent_name,
		"other_description": listener.personality.description if listener.personality else "",
		"relationship": rel.get_summary(),
		"affinity": "%.0f" % rel.affinity,
		"history": history_text,
		"mood": speaker.personality.get_mood(speaker.needs.get_all_values()) if speaker.personality else "neutral",
		# Few-shot register lines for the preset cast; resolves to "" for
		# procedural agents so the template block simply disappears.
		"voice_block": speaker.personality.get_voice_block() if speaker.personality else "",
		# Both resolve to "" for agents with nothing to hide or no rumor heard,
		# so the placeholders always disappear from the template.
		"secret_line": SecretManager.denial_prompt_line(speaker.agent_name),
		"gossip_line": SecretManager.gossip_prompt_line(speaker.agent_name, listener.agent_name),
	})

	var format_schema := {
		"type": "object",
		"properties": {
			"line": {"type": "string"},
		},
		"required": ["line"],
	}

	LLMManager.request_chat(
		[{"role": "user", "content": prompt}],
		format_schema,
		func(success: bool, data: Dictionary, _error: String) -> void:
			_waiting_for_response = false
			var line := ""
			if success and data.has("line"):
				line = LLMSanitizer.clean_line(str(data["line"]))
			if line != "":
				_line_kind = "llm"
				_on_line_received(speaker, listener, line)
			else:
				_on_line_received(speaker, listener, _heuristic_line(speaker, listener)),
		LLMManager.Priority.HIGH,
		{"temperature": 0.9},  # dialogue wants sparkle; decisions run cooler
	)


func _on_line_received(speaker: Node2D, _listener: Node2D, line: String) -> void:
	if not is_instance_valid(speaker) or not _participants_valid():
		_abort()
		return
	_history.append({"speaker": speaker.agent_name, "line": line})
	speaker.show_speech(line, Config.CONVERSATION_LINE_DURATION, _tone(speaker, _listener))
	EventBus.conversation_line.emit(speaker.agent_name, line)
	EventBus.conversation_turn.emit(speaker.agent_name, _listener.agent_name, line, _line_kind, _tone(speaker, _listener))
	_showing_line = true
	_line_timer = Config.CONVERSATION_LINE_DURATION + 0.5


func _tone(speaker: Node2D, listener: Node2D) -> String:
	## How this exchange should read at a glance: romantic pink, hostile red,
	## or neutral. Derived from the pair's relationship, not the line text —
	## reliable with or without an LLM.
	if _is_confession:
		return "romantic"
	var rel: RelationshipEntry = speaker.relationships.get_relationship(listener.agent_name)
	if rel.relationship_status == RelationshipEntry.Status.DATING \
			or rel.relationship_status == RelationshipEntry.Status.PARTNERS \
			or rel.romantic_interest > 40.0:
		return "romantic"
	if rel.affinity < -20.0:
		return "hostile"
	return ""


func _end_conversation() -> void:
	if not _participants_valid():
		_abort()
		return
	# Capture affinity before the relationship update so the outcome can be
	# shown at the scene as a floating delta.
	var before_ab: float = agent_a.relationships.get_relationship(agent_b.agent_name).affinity
	var before_ba: float = agent_b.relationships.get_relationship(agent_a.agent_name).affinity

	# Store conversation as memory for both agents
	var convo_summary := _summarize_conversation()
	agent_a.memory.add_conversation(
		"%s had a conversation with %s: %s" % [agent_a.agent_name, agent_b.agent_name, convo_summary],
		agent_b.agent_name, 5.0
	)
	agent_b.memory.add_conversation(
		"%s had a conversation with %s: %s" % [agent_b.agent_name, agent_a.agent_name, convo_summary],
		agent_a.agent_name, 5.0
	)

	# Update relationships
	agent_a.relationships.update_after_interaction(agent_b.agent_name, convo_summary, true)
	agent_b.relationships.update_after_interaction(agent_a.agent_name, convo_summary, true)

	# WHERE the conversation happened matters: SynergyManager zones with a
	# social block scale the romance/gossip rolls at the pair's midpoint.
	# (Confide scaling lives inside SecretManager itself.)
	var zone_mid: Vector2 = (agent_a.global_position + agent_b.global_position) / 2.0
	var romance_scale: float = SynergyManager.social_multiplier(zone_mid, "romance")
	var gossip_scale: float = SynergyManager.social_multiplier(zone_mid, "gossip")

	# Good conversations slowly kindle romance (compatibility-weighted)
	agent_a.relationships.update_romance(agent_b.agent_name, true, romance_scale)
	agent_b.relationships.update_romance(agent_a.agent_name, true, romance_scale)

	# Gossip travels: each side may pass on something juicy about a third
	# party, secondhand and slightly warped (RumorMill).
	RumorMill.maybe_pass(agent_a, agent_b, gossip_scale)
	RumorMill.maybe_pass(agent_b, agent_a, gossip_scale)

	# Secrets move too: a holder may confide in someone trusted, and someone
	# who already knows may needle the holder. Mechanics only — the spoken
	# lines above were flavor (SecretManager, M7).
	SecretManager.process_conversation_end(agent_a, agent_b)

	# Restore social need
	agent_a.needs.restore(NeedType.Type.SOCIAL, 20.0)
	agent_b.needs.restore(NeedType.Type.SOCIAL, 20.0)

	# One glance tells you how it went: ♥ +4 rising over the scene, or ✕ -6.
	var after_ab: float = agent_a.relationships.get_relationship(agent_b.agent_name).affinity
	var after_ba: float = agent_b.relationships.get_relationship(agent_a.agent_name).affinity
	var delta := ((after_ab - before_ab) + (after_ba - before_ba)) / 2.0
	if absf(delta) >= 1.0 and not _is_confession:
		var world := agent_a.get_tree().get_first_node_in_group("world")
		var mid: Vector2 = (agent_a.global_position + agent_b.global_position) / 2.0
		if delta > 0.0:
			FloatingText.spawn(world, mid, "<3 +%d" % roundi(delta), Color(1.0, 0.55, 0.7))
		else:
			FloatingText.spawn(world, mid, "x %d" % roundi(delta), Color(1.0, 0.45, 0.4))

	# Handle confession outcome
	if _is_confession:
		_process_confession()

	# Request reflection from LLM
	_request_reflection(agent_a, agent_b)
	_request_reflection(agent_b, agent_a)

	# Exit talking state
	agent_a.exit_talking_state()
	agent_b.exit_talking_state()

	EventBus.conversation_ended.emit(agent_a.agent_name, agent_b.agent_name)
	conversation_finished.emit(agent_a.agent_name, agent_b.agent_name)
	queue_free()


func _process_confession() -> void:
	var rel_b: RelationshipEntry = agent_b.relationships.get_relationship(agent_a.agent_name)
	var accepted: bool = rel_b.romantic_interest > 40.0
	EventBus.confession_made.emit(agent_a.agent_name, agent_b.agent_name, accepted)
	var world := agent_a.get_tree().get_first_node_in_group("world")
	var mid: Vector2 = (agent_a.global_position + agent_b.global_position) / 2.0
	if accepted:
		FloatingText.spawn(world, mid, "<3 <3 <3", Color(1.0, 0.55, 0.7))
	else:
		FloatingText.spawn(world, mid + Vector2(0, -8), "<3 . . .", Color(0.75, 0.6, 0.65))
	if accepted:
		var rel_a: RelationshipEntry = agent_a.relationships.get_relationship(agent_b.agent_name)
		rel_a.relationship_status = RelationshipEntry.Status.DATING
		rel_b.relationship_status = RelationshipEntry.Status.DATING
		rel_a.add_tag("partner")
		rel_b.add_tag("partner")
		EventBus.romance_started.emit(agent_a.agent_name, agent_b.agent_name)
		EventBus.narrative_event.emit(
			"%s confessed feelings to %s, and they started dating!" % [agent_a.agent_name, agent_b.agent_name],
			[agent_a.agent_name, agent_b.agent_name], 9.0
		)
		agent_a.memory.add_memory(MemoryEntry.MemoryType.CONVERSATION,
			"%s confessed feelings to %s and they accepted! They are now dating." % [agent_a.agent_name, agent_b.agent_name],
			10.0, PackedStringArray([agent_b.agent_name]))
		agent_b.memory.add_memory(MemoryEntry.MemoryType.CONVERSATION,
			"%s confessed their feelings, and %s said yes! They are now dating." % [agent_a.agent_name, agent_b.agent_name],
			10.0, PackedStringArray([agent_a.agent_name]))
	else:
		EventBus.narrative_event.emit(
			"%s confessed feelings to %s, but was rejected." % [agent_a.agent_name, agent_b.agent_name],
			[agent_a.agent_name, agent_b.agent_name], 7.0
		)
		agent_a.memory.add_memory(MemoryEntry.MemoryType.CONVERSATION,
			"%s confessed feelings to %s but was rejected. This is heartbreaking." % [agent_a.agent_name, agent_b.agent_name],
			9.0, PackedStringArray([agent_b.agent_name]))


func _request_reflection(agent: Node2D, other: Node2D) -> void:
	if not LLMManager.is_available:
		return
	var rel: RelationshipEntry = agent.relationships.get_relationship(other.agent_name)
	var prompt: String
	if rel.romantic_interest > 30.0 or rel.relationship_status != RelationshipEntry.Status.NONE:
		# Romance is brewing: reflect through the romantic template instead.
		prompt = PromptBuilder.build("romantic_reflect", {
			"name": agent.agent_name,
			"personality": agent.personality.get_personality_summary() if agent.personality else "",
			"relationships": "%s: %s" % [other.agent_name, rel.get_summary()],
		})
	else:
		prompt = PromptBuilder.build("conversation_reflect", {
			"name": agent.agent_name,
			"other_name": other.agent_name,
			"relationship": rel.get_summary(),
			"conversation_summary": _summarize_conversation(),
			"personality": agent.personality.get_personality_summary() if agent.personality else "",
		})
	var format_schema := {
		"type": "object",
		"properties": {
			"feeling": {"type": "string"},
			"opinion_change": {"type": "string"},
		},
		"required": ["feeling"],
	}
	LLMManager.request_chat(
		[{"role": "user", "content": prompt}],
		format_schema,
		func(success: bool, data: Dictionary, _error: String) -> void:
			if success:
				var feeling: String = data.get("feeling", "")
				if feeling != "":
					agent.memory.add_reflection(
						"%s reflects on conversation with %s: %s" % [agent.agent_name, other.agent_name, feeling]
					),
		LLMManager.Priority.LOW,
	)


func _summarize_conversation() -> String:
	if _history.is_empty():
		return "a brief exchange"
	var parts: PackedStringArray = []
	var limit := mini(3, _history.size())
	for i in range(limit):
		parts.append("%s said '%s'" % [_history[i]["speaker"], _history[i]["line"]])
	return "; ".join(parts)


func _format_history() -> String:
	if _history.is_empty():
		return "(conversation just started)"
	var lines: PackedStringArray = []
	for entry in _history:
		lines.append("%s: %s" % [entry["speaker"], entry["line"]])
	return "\n".join(lines)


## Coverage contract for resources/dialogue/conversation.json.
const POOL_EXPECTATIONS := {
	"confess": {"base": 8},
	"accept": {"base": 8},
	"reject": {"base": 8},
	"probe": {"base": 4},
	"deflect": {"base": 4},
	"memory": {"base": 3, "emotion": 1},
	"trait": {
		"openness": 7,
		"conscientiousness": 7,
		"extraversion": 7,
		"agreeableness": 7,
		"neuroticism": 7,
	},
	"mourning": {"base": 8},
	"need": {"tired": 18, "hungry": 18, "stressed": 18},
	"romantic": {"base": 20, "late": 3},
	"positive": {"base": 25},
	"negative": {"base": 25},
	"neutral": {"base": 25, "late": 2},
}

const ALLOWED_TOKENS: PackedStringArray = [
	"speaker", "listener", "quirk", "goal", "l_quirk",
	"greeting", "time", "deceased", "memory", "emotion",
]


func _heuristic_line(speaker: Node2D, listener: Node2D) -> String:
	var rel: RelationshipEntry = speaker.relationships.get_relationship(listener.agent_name)
	var s_name: String = speaker.agent_name
	var l_name: String = listener.agent_name
	var base_tokens := {"speaker": s_name, "listener": l_name}

	# --- Confession lines ---
	if _is_confession and _current_turn == 0:
		_line_kind = "confess"
		return DialoguePools.draw("conversation", "confess", "base", base_tokens)

	if _is_confession and _current_turn == 1:
		if rel.romantic_interest > 40.0:
			_line_kind = "accept"
			return DialoguePools.draw("conversation", "accept", "base", base_tokens)
		else:
			_line_kind = "reject"
			return DialoguePools.draw("conversation", "reject", "base", base_tokens)

	# --- Secrets flavor (M7): the mechanics run at wrap-up in SecretManager;
	# these lines just make the tension audible on the floor. ---
	if SecretManager.knows(s_name, l_name) and SecretManager.has_hidden_secret(l_name) and randf() < 0.3:
		_line_kind = "probe"
		return DialoguePools.draw("conversation", "probe", "base", base_tokens)
	if SecretManager.has_hidden_secret(s_name) and randf() < 0.15:
		_line_kind = "deflect"
		return DialoguePools.draw("conversation", "deflect", "base", base_tokens)

	# --- Parametric helpers ---
	var quirk: String = _random_from_array(speaker.personality.quirks) if speaker.personality and not speaker.personality.quirks.is_empty() else ""
	var goal: String = _random_from_array(speaker.personality.goals) if speaker.personality and not speaker.personality.goals.is_empty() else ""
	var l_quirk: String = _random_from_array(listener.personality.quirks) if listener.personality and not listener.personality.quirks.is_empty() else ""

	var hour: int = TimeManager.hours
	var time_greeting: String = "Morning" if hour < 12 else ("Afternoon" if hour < 17 else "Evening")
	var is_late: bool = hour >= 20 or hour < 6

	var tokens := {
		"speaker": s_name,
		"listener": l_name,
		"quirk": quirk if quirk != "" else "that thing I do",
		"goal": goal if goal != "" else "what I'm working toward",
		"l_quirk": l_quirk if l_quirk != "" else "your thing",
		"greeting": time_greeting,
		"time": TimeManager.time_string,
	}

	# --- Memory-driven lines (20% chance: reference a recent memory) ---
	if speaker.memory and randf() < 0.2:
		var recent: Array = speaker.memory.get_recent(3)
		if not recent.is_empty():
			var mem: MemoryEntry = recent[randi() % recent.size()]
			var mem_line := _memory_driven_line(s_name, mem, tokens)
			if mem_line != "":
				_line_kind = "memory"
				return mem_line

	# --- Personality-driven lines (25% chance: trait-specific dialogue) ---
	if speaker.personality and randf() < 0.25:
		var trait_line := _personality_driven_line(speaker, tokens)
		if trait_line != "":
			_line_kind = "trait"
			return trait_line

	# --- Behavior modifier lines (mourning, avoidance) ---
	if speaker.has_method("get_active_modifiers"):
		var mods: Array = speaker.get_active_modifiers()
		for mod in mods:
			if mod.get("type", "") == "mourning" and randf() < 0.5:
				_line_kind = "mourning"
				var mourn_tokens := tokens.duplicate()
				mourn_tokens["deceased"] = str(mod.get("target", "someone"))
				return DialoguePools.draw("conversation", "mourning", "base", mourn_tokens)

	# --- Need-based lines (40% chance if any need is critical) ---
	var energy_val: float = speaker.needs.get_value(NeedType.Type.ENERGY)
	var hunger_val: float = speaker.needs.get_value(NeedType.Type.HUNGER)
	var productivity_val: float = speaker.needs.get_value(NeedType.Type.PRODUCTIVITY)

	var need_buckets: Array[String] = []
	if energy_val < 30.0:
		need_buckets.append("tired")
	if hunger_val < 30.0:
		need_buckets.append("hungry")
	if productivity_val < 30.0:
		need_buckets.append("stressed")

	if not need_buckets.is_empty() and randf() < 0.4:
		var chosen_bucket: String = need_buckets[randi() % need_buckets.size()]
		_line_kind = "need"
		return DialoguePools.draw("conversation", "need", chosen_bucket, tokens)

	# --- Romantic lines (romantic_interest > 40 OR dating/partners) ---
	var is_romantic: bool = rel.romantic_interest > 40.0 or rel.relationship_status == RelationshipEntry.Status.DATING or rel.relationship_status == RelationshipEntry.Status.PARTNERS
	if is_romantic:
		_line_kind = "romantic"
		var romantic_buckets: Array[String] = ["base"]
		if is_late:
			romantic_buckets.append("late")
		return DialoguePools.draw_buckets("conversation", "romantic", romantic_buckets, tokens)

	# --- Relationship-tier lines ---
	if rel.affinity > 30.0:
		_line_kind = "positive"
		return DialoguePools.draw("conversation", "positive", "base", tokens)
	elif rel.affinity < -20.0:
		_line_kind = "negative"
		return DialoguePools.draw("conversation", "negative", "base", tokens)
	else:
		_line_kind = "neutral"
		var neutral_buckets: Array[String] = ["base"]
		if is_late:
			neutral_buckets.append("late")
		return DialoguePools.draw_buckets("conversation", "neutral", neutral_buckets, tokens)


func _random_from_array(arr: Array) -> String:
	if arr.is_empty():
		return ""
	return str(arr[randi() % arr.size()])


func _memory_driven_line(s_name: String, mem: MemoryEntry, tokens: Dictionary) -> String:
	## Reference a recent memory — but only one that survives being SPOKEN.
	## Splicing raw memory prose produced bubbles like "remember when hugo had
	## a conversation with dex: hugo said 'i...? That was something." — a
	## playtester's single worst line in the game. Colons mean transcripts or
	## quotes (unspeakable); mid-sentence truncation reads as machine output;
	## and lowercasing mangled proper names. Unusable memory -> return "" and
	## let the normal pools handle the turn.
	if mem.type == MemoryEntry.MemoryType.CONVERSATION:
		return ""
	var desc: String = mem.description
	if ":" in desc or desc.length() > 70:
		return ""
	# Third-person memories start with the speaker's own name; make them
	# first-person instead of quoting themselves ("I keep thinking about
	# Hugo used the couch" -> "...about that time I used the couch").
	if desc.begins_with(s_name + " "):
		desc = "that time I " + desc.substr(s_name.length() + 1)
	desc = desc.trim_suffix(".")

	var mem_tokens := tokens.duplicate()
	mem_tokens["memory"] = desc
	if mem.emotion != "" and mem.emotion != "neutral":
		mem_tokens["emotion"] = mem.emotion
	var buckets: Array[String] = ["base", "emotion"]
	return DialoguePools.draw_buckets("conversation", "memory", buckets, mem_tokens)


func _personality_driven_line(speaker: Node2D, tokens: Dictionary) -> String:
	## Generate a line driven by the speaker's dominant personality trait.
	var p: PersonalityProfile = speaker.personality
	if not p:
		return ""

	# Find dominant trait
	var traits := {
		"openness": p.openness,
		"conscientiousness": p.conscientiousness,
		"extraversion": p.extraversion,
		"agreeableness": p.agreeableness,
		"neuroticism": p.neuroticism,
	}
	var max_trait: String = ""
	var max_val: float = 0.0
	for t in traits:
		if traits[t] > max_val:
			max_val = traits[t]
			max_trait = t
	if max_trait == "":
		return ""
	return DialoguePools.draw("conversation", "trait", max_trait, tokens)
