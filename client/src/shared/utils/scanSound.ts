export function playScanBeep(kind: 'success' | 'error'): void {
    if (typeof window === 'undefined') return
    try {
        const AudioCtx = window.AudioContext || (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext
        if (!AudioCtx) return
        const ctx = new AudioCtx()
        const oscillator = ctx.createOscillator()
        const gain = ctx.createGain()

        oscillator.type = kind === 'success' ? 'sine' : 'sawtooth'
        oscillator.frequency.setValueAtTime(kind === 'success' ? 880 : 240, ctx.currentTime)
        if (kind === 'success') {
            oscillator.frequency.setValueAtTime(1180, ctx.currentTime + 0.06)
        }

        gain.gain.setValueAtTime(0.08, ctx.currentTime)
        gain.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + (kind === 'success' ? 0.14 : 0.28))

        oscillator.connect(gain)
        gain.connect(ctx.destination)
        oscillator.start()
        oscillator.stop(ctx.currentTime + (kind === 'success' ? 0.15 : 0.3))
        oscillator.onended = () => {
            void ctx.close().catch(() => {})
        }
    } catch {
        // Ignore audio context restrictions
    }
}

export function printBatchLabelSlip(opts: {
    title: string
    batchCode: string
    metaRows: { label: string; value: string }[]
    items: { barcode: string; detail: string; extra?: string }[]
}): void {
    const w = window.open('', '_blank', 'width=760,height=640')
    if (!w) {
        window.print()
        return
    }

    const svgEl = document.querySelector(`[aria-label="Mã vạch ${opts.batchCode}"]`)?.outerHTML ?? ''
    const rowsHtml = opts.metaRows
        .map((r) => `<tr><td style="padding:4px 8px;color:#555">${r.label}</td><td style="padding:4px 8px;font-weight:600">${r.value}</td></tr>`)
        .join('')
    const itemsHtml = opts.items
        .map(
            (i, idx) =>
                `<tr><td style="padding:5px 8px;border:1px solid #ddd">${idx + 1}</td><td style="padding:5px 8px;border:1px solid #ddd;font-family:monospace;font-weight:700">${i.barcode}</td><td style="padding:5px 8px;border:1px solid #ddd">${i.detail}</td><td style="padding:5px 8px;border:1px solid #ddd">${i.extra ?? ''}</td></tr>`,
        )
        .join('')

    w.document.write(`<!doctype html>
<html>
<head>
<meta charset="utf-8" />
<title>${opts.title} - ${opts.batchCode}</title>
<style>
body { font-family: Arial, sans-serif; padding: 20px; color: #111; }
.header { text-align: center; border-bottom: 2px solid #222; padding-bottom: 12px; margin-bottom: 14px; }
.barcode-box { display: inline-block; padding: 8px 14px; border: 1px solid #ccc; border-radius: 6px; margin-top: 8px; }
.barcode-box svg { width: 280px; height: 64px; }
.batch-code { font-family: monospace; font-size: 18px; font-weight: 700; letter-spacing: 1px; margin-top: 4px; }
table { width: 100%; border-collapse: collapse; margin-top: 12px; font-size: 13px; }
th { background: #f3f4f6; text-align: left; padding: 6px 8px; border: 1px solid #ddd; }
@media print { button { display: none; } }
</style>
</head>
<body>
<div class="header">
  <h2 style="margin:0 0 4px">${opts.title}</h2>
  <div class="barcode-box">${svgEl}<div class="batch-code">${opts.batchCode}</div></div>
</div>
<table>${rowsHtml}</table>
<table>
  <thead><tr><th>#</th><th>Mã túi máu</th><th>Thông tin chế phẩm</th><th>Ghi chú</th></tr></thead>
  <tbody>${itemsHtml}</tbody>
</table>
</body>
</html>`)
    w.document.close()
    w.focus()
    w.setTimeout(() => w.print(), 200)
}
