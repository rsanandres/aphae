class_name DialoguePools
## The voice pipeline's read side. String pools live in
## resources/dialogue/<domain>.json as kind -> bucket -> lines; consumers
## draw through draw() / draw_buckets() / draw_entry(), which interpolate
## {tokens}, skip any line whose token is missing or empty, and avoid
## repeating any template in a session until its pool is exhausted.
## Growing a pool is a JSON edit (or a tools/generate_dialogue.py run
## against a local model); no code changes.

static var _cache: Dictionary = {}
static var _drawn: Dictionary = {}       # pool_key -> Dictionary (item_key -> true)
static var _last_drawn: Dictionary = {}  # pool_or_bucket_key -> item_key


static func reset_session() -> void:
	## Clear per-session no-repeat history (new game, load save, tests).
	_drawn.clear()
	_last_drawn.clear()


static func domain_data(domain: String) -> Dictionary:
	if _cache.has(domain):
		return _cache[domain]
	var parsed: Dictionary = {}
	var file := FileAccess.open("res://resources/dialogue/%s.json" % domain, FileAccess.READ)
	if file:
		var raw: Variant = JSON.parse_string(file.get_as_text())
		if raw is Dictionary:
			parsed = raw
	else:
		push_warning("DialoguePools: no pool file for domain '%s'" % domain)
	_cache[domain] = parsed
	return parsed


static func fill(domain: String, kind: String, bucket: String, tokens: Dictionary = {}) -> Array[String]:
	## All lines of one bucket with {tokens} interpolated. A line that needs
	## a token the caller didn't supply (or supplied empty) is dropped from
	## this draw rather than shipped with a hole in it.
	var out: Array[String] = []
	var lines := _raw_bucket(domain, kind, bucket)
	for raw in lines:
		if not raw is String:
			continue
		var rendered := _interpolate(str(raw), tokens)
		if rendered != "":
			out.append(rendered)
	return out


static func entries(domain: String, kind: String, bucket: String) -> Array[Dictionary]:
	## All structured {id, text} entries of one bucket (e.g. secrets).
	var out: Array[Dictionary] = []
	var raw_list := _raw_bucket(domain, kind, bucket)
	for item in raw_list:
		if item is Dictionary:
			var d: Dictionary = item
			var id := str(d.get("id", "")).strip_edges()
			var text := str(d.get("text", "")).strip_edges()
			if id != "" and text != "":
				out.append({"id": id, "text": text})
	return out


static func draw(domain: String, kind: String, bucket: String, tokens: Dictionary = {},
		rng: RandomNumberGenerator = null, exclude: Array[String] = []) -> String:
	## Per-session no-repeat draw from a single bucket.
	var buckets: Array[String] = [bucket]
	return draw_buckets(domain, kind, buckets, tokens, rng, exclude)


static func draw_buckets(domain: String, kind: String, buckets: Array[String], tokens: Dictionary = {},
		rng: RandomNumberGenerator = null, exclude: Array[String] = []) -> String:
	## Per-session no-repeat draw across one or more buckets of domain/kind.
	## Tracks drawn templates per session so no template is reused until every
	## eligible template in the pool has been drawn; resets cleanly on exhaustion
	## and avoids repeating the immediately preceding draw when possible.
	var candidates: Array[Dictionary] = []
	for bucket: String in buckets:
		var raw_list := _raw_bucket(domain, kind, bucket)
		for raw in raw_list:
			if not raw is String:
				continue
			var tmpl := str(raw)
			var rendered := _interpolate(tmpl, tokens)
			if rendered == "":
				continue
			if rendered in exclude:
				continue
			candidates.append({
				"key": "%s:%s" % [bucket, tmpl],
				"bucket": bucket,
				"line": rendered,
			})
	if candidates.is_empty():
		return ""
	var pool_key := "%s/%s" % [domain, kind]
	var last_key := "%s/%s" % [pool_key, buckets[0]] if buckets.size() == 1 else pool_key
	var chosen := _pick_no_repeat(pool_key, last_key, candidates, rng)
	return str(chosen.get("line", ""))


static func draw_entry(domain: String, kind: String, bucket: String,
		rng: RandomNumberGenerator = null) -> Dictionary:
	## Per-session no-repeat draw from a structured {id, text} bucket.
	var list := entries(domain, kind, bucket)
	if list.is_empty():
		return {}
	var candidates: Array[Dictionary] = []
	for item: Dictionary in list:
		candidates.append({
			"key": "%s:%s" % [bucket, str(item["id"])],
			"bucket": bucket,
			"entry": item,
		})
	var pool_key := "%s/%s" % [domain, kind]
	var last_key := "%s/%s" % [pool_key, bucket]
	var chosen := _pick_no_repeat(pool_key, last_key, candidates, rng)
	var picked: Variant = chosen.get("entry", {})
	return picked as Dictionary if picked is Dictionary else {}


static func mark_entry_drawn(domain: String, kind: String, bucket: String, entry_id: String) -> void:
	## Record an explicitly looked-up entry as drawn for this session so later
	## random draws prefer unused entries first.
	if entry_id.strip_edges() == "":
		return
	var pool_key := "%s/%s" % [domain, kind]
	if not _drawn.has(pool_key):
		_drawn[pool_key] = {}
	var used: Dictionary = _drawn[pool_key]
	var item_key := "%s:%s" % [bucket, entry_id]
	used[item_key] = true
	_last_drawn[pool_key] = item_key
	_last_drawn["%s/%s" % [pool_key, bucket]] = item_key


static func lint(domain: String, expected: Dictionary,
		allowed_tokens: PackedStringArray = PackedStringArray()) -> PackedStringArray:
	## Coverage and schema check: expected is {kind: {bucket: min_count}}.
	## Returns one message per hole or malformed entry — empty means clean.
	var problems := PackedStringArray()
	var kinds: Dictionary = domain_data(domain)
	if kinds.is_empty():
		problems.append("%s: pool file missing or empty" % domain)
		return problems
	for kind in expected:
		var kind_name := str(kind)
		var buckets: Variant = kinds.get(kind_name, null)
		if not buckets is Dictionary:
			problems.append("%s/%s: kind missing" % [domain, kind_name])
			continue
		for bucket in expected[kind]:
			var bucket_name := str(bucket)
			var need := int(expected[kind][bucket])
			var lines: Variant = (buckets as Dictionary).get(bucket_name, null)
			if not lines is Array:
				problems.append("%s/%s/%s: bucket missing or not an array" % [domain, kind_name, bucket_name])
				continue
			var arr: Array = lines
			if arr.size() < need:
				problems.append("%s/%s/%s: %d lines, need %d" % [domain, kind_name, bucket_name, arr.size(), need])
			var seen_ids: Dictionary = {}
			for idx in range(arr.size()):
				var item: Variant = arr[idx]
				var text := ""
				if item is String:
					text = str(item)
					if text.strip_edges() == "":
						problems.append("%s/%s/%s[%d]: blank string" % [domain, kind_name, bucket_name, idx])
						continue
				elif item is Dictionary:
					var d: Dictionary = item
					var id_val: Variant = d.get("id", null)
					var text_val: Variant = d.get("text", null)
					if not id_val is String or str(id_val).strip_edges() == "":
						problems.append("%s/%s/%s[%d]: entry missing non-empty id" % [domain, kind_name, bucket_name, idx])
						continue
					if not text_val is String or str(text_val).strip_edges() == "":
						problems.append("%s/%s/%s[%d]: entry missing non-empty text" % [domain, kind_name, bucket_name, idx])
						continue
					var entry_id := str(id_val)
					if seen_ids.has(entry_id):
						problems.append("%s/%s/%s[%d]: duplicate id '%s'" % [domain, kind_name, bucket_name, idx, entry_id])
					seen_ids[entry_id] = true
					text = str(text_val)
				else:
					problems.append("%s/%s/%s[%d]: unsupported entry type" % [domain, kind_name, bucket_name, idx])
					continue
				if not allowed_tokens.is_empty():
					for tok: String in _tokens_in(text):
						if tok not in allowed_tokens:
							problems.append("%s/%s/%s[%d]: unknown token '{%s}'" % [domain, kind_name, bucket_name, idx, tok])
	return problems


static func _raw_bucket(domain: String, kind: String, bucket: String) -> Array:
	var kinds: Dictionary = domain_data(domain)
	var buckets: Variant = kinds.get(kind, {})
	if not buckets is Dictionary:
		return []
	var lines: Variant = (buckets as Dictionary).get(bucket, [])
	if not lines is Array:
		return []
	return lines as Array


static func _interpolate(tmpl: String, tokens: Dictionary) -> String:
	var line := tmpl
	for token_name: String in _tokens_in(line):
		var value := str(tokens.get(token_name, ""))
		if value.strip_edges() == "":
			return ""
		line = line.replace("{%s}" % token_name, value)
	return line


static func _pick_no_repeat(pool_key: String, last_key: String,
		candidates: Array[Dictionary], rng: RandomNumberGenerator) -> Dictionary:
	if not _drawn.has(pool_key):
		_drawn[pool_key] = {}
	var used: Dictionary = _drawn[pool_key]
	var fresh: Array[Dictionary] = []
	for cand: Dictionary in candidates:
		if not used.has(cand["key"]):
			fresh.append(cand)
	if fresh.is_empty():
		for cand: Dictionary in candidates:
			used.erase(cand["key"])
		var prev_key := str(_last_drawn.get(last_key, _last_drawn.get(pool_key, "")))
		for cand: Dictionary in candidates:
			if candidates.size() == 1 or str(cand["key"]) != prev_key:
				fresh.append(cand)
		if fresh.is_empty():
			fresh = candidates.duplicate()
	var idx: int = rng.randi() % fresh.size() if rng != null else randi() % fresh.size()
	var chosen: Dictionary = fresh[idx]
	var chosen_key := str(chosen["key"])
	used[chosen_key] = true
	_last_drawn[pool_key] = chosen_key
	_last_drawn["%s/%s" % [pool_key, str(chosen["bucket"])]] = chosen_key
	return chosen


static func _tokens_in(line: String) -> PackedStringArray:
	var out := PackedStringArray()
	var i := 0
	while true:
		var open := line.find("{", i)
		if open == -1:
			break
		var close := line.find("}", open + 1)
		if close == -1:
			break
		var token := line.substr(open + 1, close - open - 1)
		if token != "" and token not in out:
			out.append(token)
		i = close + 1
	return out
