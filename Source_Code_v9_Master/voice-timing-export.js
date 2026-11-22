// Export only the saved WhisperX alignment. Never infer or invent timestamps.
(() => {
  const button = document.createElement('button');
  button.id = 'studio-export-timing'; button.type = 'button';
  button.textContent = '↓ Download timing / transcript';
  button.title = 'Export the saved word alignment as SRT or TXT';
  button.style.cssText = 'width:100%;margin-top:11px;padding:10px 12px;border:1px solid #b9d3c2;border-radius:10px;background:#edf4ef;color:#174f39;font-weight:650;text-align:center';
  const anchor = $('studio-narration');
  if (anchor) anchor.after(button); else document.body.appendChild(button);

  const priorDraw = drawStudio;
  drawStudio = function () { priorDraw(); button.disabled = !(project?.words?.length > 0); button.title = button.disabled ? 'Finish WhisperX word alignment first' : 'Export the saved word alignment as SRT or TXT'; };
  drawStudio();

  function checkedWords() {
    const source = project?.words;
    if (!Array.isArray(source) || !source.length) throw Error('Word alignment अभी तैयार नहीं है। पहले WhisperX timing पूरा करें।');
    let previous = -1;
    return source.map((item, index) => {
      const word = String(item?.word ?? '').trim();
      const start = Number(item?.start), end = Number(item?.end);
      if (!word || !Number.isFinite(start) || !Number.isFinite(end) || start < 0 || end <= start || start < previous)
        throw Error('Saved alignment में word ' + (index + 1) + ' की timing अधूरी या गलत है। Export रोका गया।');
      previous = start;
      return { word, start, end };
    });
  }
  function millis(seconds) { return Math.round(seconds * 1000); }
  function clock(ms, srt) {
    const hours = Math.floor(ms / 3600000), minutes = Math.floor(ms / 60000) % 60, seconds = Math.floor(ms / 1000) % 60, fraction = ms % 1000;
    const two = n => String(n).padStart(2, '0');
    return two(hours) + ':' + two(minutes) + ':' + two(seconds) + (srt ? ',' : '.') + String(fraction).padStart(3, '0');
  }
  function groups(words, mode, count) {
    if (mode === 'all') return [words];
    const size = mode === 'word' ? 1 : count;
    const result = []; for (let i = 0; i < words.length; i += size) result.push(words.slice(i, i + size)); return result;
  }
  function exportText(words, format, mode, count, times) {
    const rows = groups(words, mode, count);
    if (format === 'srt') return rows.map((row, index) => {
      const start = millis(row[0].start), end = millis(row[row.length - 1].end);
      if (end <= start) throw Error('Subtitle ' + (index + 1) + ' has no valid millisecond duration.');
      return (index + 1) + '\r\n' + clock(start, true) + ' --> ' + clock(end, true) + '\r\n' + row.map(x => x.word).join(' ');
    }).join('\r\n\r\n') + '\r\n';
    return rows.map(row => {
      const text = row.map(x => x.word).join(' ');
      return times ? '[' + clock(millis(row[0].start), false) + ' → ' + clock(millis(row[row.length - 1].end), false) + '] ' + text : text;
    }).join('\r\n') + '\r\n';
  }
  function field(label, control) { const wrapper = document.createElement('label'); wrapper.className = 'field'; wrapper.style.marginBottom = '14px'; const caption = document.createElement('span'); caption.textContent = label; wrapper.append(caption, control); return wrapper; }
  button.onclick = () => {
    let words; try { words = checkedWords(); } catch (e) { notice(e.message, true); return; }
    panel('Download voice timing');
    const intro = el('p', words.length + ' saved WhisperX words · exact word timestamps · no estimated timing', 'helper'); intro.style.marginBottom = '16px'; dialogBody.append(intro);
    const format = document.createElement('select'); format.append(new Option('Subtitles (.srt)', 'srt'), new Option('Transcript (.txt)', 'txt'));
    const mode = document.createElement('select'); mode.append(new Option('One word per entry', 'word'), new Option('Set words per line', 'lines'), new Option('Whole transcript on one line', 'all'));
    const count = document.createElement('input'); count.type = 'number'; count.min = '1'; count.max = '30'; count.step = '1'; count.value = '6'; count.setAttribute('aria-label', 'Words per line');
    const timestamps = document.createElement('input'); timestamps.type = 'checkbox'; timestamps.checked = true; timestamps.style.width = 'auto'; timestamps.style.marginRight = '9px';
    const timeLabel = document.createElement('label'); timeLabel.append(timestamps, document.createTextNode('Include timestamps')); timeLabel.style.display = 'block'; timeLabel.style.margin = '10px 0';
    const countField = field('Words per subtitle / line (1–30)', count);
    const preview = document.createElement('pre'); preview.style.cssText = 'white-space:pre-wrap;overflow-wrap:anywhere;max-height:180px;overflow:auto;background:#edf4ef;padding:12px;border-radius:10px;font-size:12px';
    const info = document.createElement('p'); info.className = 'helper';
    const download = el('button', 'Download .srt', 'primary'); download.type = 'button';
    function render() {
      const srt = format.value === 'srt';
      if (srt && mode.value === 'all') mode.value = 'lines';
      mode.querySelector('[value="all"]').hidden = srt;
      timestamps.checked = srt ? true : timestamps.checked; timestamps.disabled = srt;
      countField.hidden = mode.value !== 'lines';
      const n = Number(count.value); const valid = Number.isInteger(n) && n >= 1 && n <= 30;
      download.disabled = mode.value === 'lines' && !valid;
      download.textContent = srt ? 'Download .srt' : 'Download .txt';
      info.textContent = srt ? 'SRT में start–end timestamps हमेशा शामिल होंगे।' : 'TXT में timestamps optional हैं; बिना timestamps सादा transcript मिलेगा।';
      if (!download.disabled) {
        const sample = words.slice(0, Math.min(words.length, mode.value === 'word' ? 3 : Math.max(3, n * 3)));
        try { preview.textContent = exportText(sample, format.value, mode.value, n, timestamps.checked).trimEnd(); }
        catch (e) { preview.textContent = e.message; }
      } else preview.textContent = 'Words per line के लिए 1 से 30 तक संख्या चुनें।';
    }
    format.onchange = () => { timestamps.checked = format.value === 'srt'; render(); };
    for (const control of [mode, count, timestamps]) { control.onchange = render; control.oninput = render; }
    download.onclick = () => {
      try {
        const n = Number(count.value); if (mode.value === 'lines' && (!Number.isInteger(n) || n < 1 || n > 30)) throw Error('1 से 30 words per line चुनें।');
        const content = exportText(checkedWords(), format.value, mode.value, n, timestamps.checked);
        const name = String(project.name || 'voice-timing').replace(/[<>:"/\\|?*\x00-\x1f]/g, '_').trim().slice(0, 100) || 'voice-timing';
        const suffix = mode.value === 'word' ? 'words' : mode.value === 'all' ? 'transcript' : n + '-words-per-line';
        const blob = new Blob(['\uFEFF', content], { type: 'text/plain;charset=utf-8' });
        const url = URL.createObjectURL(blob), link = document.createElement('a');
        link.href = url; link.download = name + '-' + suffix + '.' + format.value; document.body.append(link); link.click(); link.remove();
        setTimeout(() => URL.revokeObjectURL(url), 30000);
        notice('Voice timing download तैयार है: ' + link.download);
      } catch (e) { notice(e.message, true); }
    };
    dialogBody.append(field('File format', format), field('How much text in each entry?', mode), countField, timeLabel, info, preview, download);
    render();
  };
})();
