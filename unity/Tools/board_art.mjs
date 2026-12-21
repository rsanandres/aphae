// From the repository root, run node unity/Tools/board_art.mjs [--check].
// Requires rsvg-convert on PATH. Byte matches verified with Node 23.11.0,
// librsvg 2.61.4 and Cairo 1.18.4. The five portraits use board_photos.py.
import { execFileSync } from 'node:child_process'
import { readFileSync, writeFileSync } from 'node:fs'

const check = process.argv.includes('--check')
function render(name, width, height, body) {
    const file = `unity/Assets/Aphae/Resources/Board/${name}.png`
    const input = `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}">${body}</svg>`
    const png = execFileSync('rsvg-convert', [], { input })
    if (!check) writeFileSync(file, png)
    else if (!png.equals(readFileSync(file))) throw new Error(`Different PNG: ${file}`)
    console.log(check ? 'Matched' : 'Wrote', file)
}

// Keep the grain and the order of its overlapping flakes deterministic.
let seed = 137
function random() {
    seed = seed * 16807 % 2147483647
    return seed / 2147483647
}

const colors = ['#f5c27f', '#693226', '#e1a361', '#6a3629', '#f9c784', '#ffdda5']
let cork = '<rect width="512" height="512" fill="#c78450"/>'
for (let i = 0; i < 34000; i++) {
    const x = random() * 518 - 4, y = random() * 518 - 4, r = 1 + random() ** 4 * 5
    const turn = random() * 360
    const shape = `M${x} ${y} l${r} ${-r * random()} ${r * .8} ${r * .81} ${-r * .89} ${r * .6}Z`
    cork += `<path transform="rotate(${turn} ${x} ${y})" d="${shape}" fill="${colors[i % colors.length]}" opacity="${.08 + random() * .27}"/>`
}
render('Cork', 512, 512, cork)

render('Pin', 96, 96, `<defs><radialGradient id="cap" cx=".32" cy=".28" r=".68"><stop stop-color="#ff9956"/><stop offset=".5" stop-color="#f44240"/><stop offset=".94" stop-color="#ad233b"/><stop offset="1" stop-color="#802635"/></radialGradient></defs>
<ellipse cx="53" cy="64" rx="38" ry="28" fill="#441e27" opacity=".28"/>
<circle cx="49" cy="54" r="35" fill="#781935"/>
<circle cx="43" cy="39" r="35" fill="url(#cap)" stroke="#93233b" stroke-width="2"/>
<ellipse cx="30" cy="23" rx="10" ry="7" fill="#fff2cf" transform="rotate(-35 30 23)"/> `)

for (const [name, d, color] of [
    ['Friends', 'M17 41L33 57L65 25 M42 62 L50 70 L83 35', '#19645b'],
    ['Rivals', 'M52 15L28 50H48L42 81L71 37H51Z', '#a33620'],
    ['Crush', 'M48 76Q1 41 22 24Q35 14 48 29Q61 14 74 24Q95 41 48 76Z', '#b52758'],
    ['Told', 'M16 48H77 M54 24L78 48L54 72', '#394366']
]) {
    const fill = name === 'Told' || name === 'Friends' ? 'none' : color
    render(name, 96, 96, `
        <circle cx="48" cy="48" r="45" fill="#fff3d9" stroke="${color}" stroke-width="6"/>
        <path d="${d}" stroke="${color}" stroke-width="8" stroke-linecap="round" stroke-linejoin="round" fill="${fill}"/>`)
}

for (const [name, color, d] of [
    ['Friends', '#16605a', 'M-1 7H49 M-1 17H49'],
    ['Rivals', '#912e27', 'M-1 13L12 5L36 19L49 11'],
    ['Crush', '#a42159', 'M-1 12H49 M24 12h0.1'],
    ['Told', '#252844', 'M-1 12H49 M16 5L26 12L16 19']
]) {
    const path = (stroke, width, transform = '') =>
        `<path transform="${transform}" d="${d}" fill="none" stroke="${stroke}" stroke-width="${width}" stroke-linejoin="round" stroke-linecap="round"/>`
    const knot = name === 'Crush' ?
        `<circle cx="24" cy="12" r="10" fill="#fff4da"/><circle cx="24" cy="12" r="7" fill="${color}"/>` : ''
    render(name + 'Thread', 48, 24, path('#fff4da', 10) + path(color, 7) + path('#ffffff60', 2, 'translate(0 -1.5)') + knot)
}
