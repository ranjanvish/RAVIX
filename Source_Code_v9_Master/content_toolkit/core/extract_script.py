import csv
import re

def parse_script_to_lines(script_path, out_lines_tsv):
    """
    Parses a markdown script formatted with lines like:
    01 (0:00-0:04): 2016 से पहले, भारत में...
    or plain numbered lines into a standard LINES.tsv format.
    """
    with open(script_path, encoding="utf-8") as f:
        text = f.read()

    lines = []
    # Match patterns like: 01 (..): text or 01: text or **01**: text
    pattern = re.compile(r"(?:^|\n)\*?\*?(\d{2})\*?\*?(?:\s*\([^)]*\))?:\s*(.+)")
    matches = pattern.findall(text)

    if matches:
        for num, line_text in matches:
            clean = line_text.strip()
            clean = re.sub(r"\[.*?\]", "", clean) # strip visual cues in brackets
            if clean:
                lines.append([num, clean])
    else:
        # Fallback: split by non-empty lines
        raw_lines = [l.strip() for l in text.splitlines() if l.strip() and not l.startswith("#")]
        for idx, l in enumerate(raw_lines, 1):
            lines.append([f"{idx:02d}", l])

    with open(out_lines_tsv, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, delimiter="\t")
        w.writerow(["id", "text"])
        w.writerows(lines)

    return out_lines_tsv
