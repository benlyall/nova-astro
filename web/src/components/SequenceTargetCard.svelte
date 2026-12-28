<script lang="ts">
  import TimeInput from './TimeInput.svelte'
  import ExposureInput from './ExposureInput.svelte'
  import ImagingPresets from './ImagingPresets.svelte'
  import { act, nova } from '../lib/state.svelte'
  import { planner, sequenceInbox } from '../lib/inbox.svelte'
  import { formatDec, formatRa, fromStellarium } from '../lib/stellarium'
  import { stellariumSettings } from '../lib/stellariumSettings.svelte'
  import { formatTimeOfDay } from '../lib/clock'
  import { duration, enabledTotals, targetTint } from '../lib/plan'
  import type { FrameType, ImagingPreset, SequenceRow, SequenceTargetPlan } from '../lib/types'

  /** One target of the night's plan: what, when, and which frames. Closed it only says so; opened, it can be changed. */
  let {
    plan = $bindable(),
    index,
    count,
    running,
    progress,
    current,
    filters,
    open,
    applied,
    ontoggle,
    onpointing,
    onapply,
    onapplyall,
    onundo,
    ondismiss,
    onremove,
    onmove,
    oncount,
  }: {
    plan: SequenceTargetPlan
    index: number
    count: number
    running: boolean
    /** This target's progress from the running (or last) sequence. */
    progress: { name: string; state: string; rows: { done: number; count: number; skipped: boolean }[]; note: string | null } | null
    current: boolean
    filters: string[]
    open: boolean
    /** The preset just used here (or from here on every target), until dismissed. */
    applied: { name: string; all: boolean } | null
    ontoggle: () => void
    /** Whether to go to a target at all; only a plan's single target can do without. */
    onpointing: (on: boolean) => void
    onapply: (preset: ImagingPreset) => void
    onapplyall: () => void
    onundo: () => void
    ondismiss: () => void
    onremove: () => void
    onmove: (by: -1 | 1) => void
    oncount: (row: number, count: number) => void
  } = $props()

  const frameTypes: FrameType[] = ['Light', 'Dark', 'Flat', 'Bias']
  const optional = (value: string) => (value.trim() === '' ? null : Number(value))

  // A DSLR has ISO instead of gain and offset: its own list when connected, the usual steps when it's away.
  const camera = $derived(nova.status?.camera)
  const isoChoices = $derived(camera?.controls?.iso?.choices ?? ['Auto', '100', '200', '400', '800', '1600', '3200', '6400', '12800'])
  const dslr = $derived(
    camera?.controls?.iso != null || /DSLR/i.test(camera?.name ?? '') || plan.rows.some((r) => r.iso != null && r.iso !== ''),
  )

  const totals = $derived(enabledTotals(plan.rows))
  const title = $derived(plan.target ? plan.target.name || 'New target' : 'Wherever the scope points')
  const when = $derived(
    [
      plan.startAfter && `from ${formatTimeOfDay(plan.startAfter)}`,
      plan.stopAt && `until ${formatTimeOfDay(plan.stopAt)}`,
      plan.minAltitude != null && `above ${plan.minAltitude}°`,
    ]
      .filter(Boolean)
      .join(', '),
  )
  const noPosition = $derived(plan.target != null && (!plan.target.ra.trim() || !plan.target.dec.trim()))

  // The settings most rows leave alone are out of the way until asked for; what they're set to always shows.
  let more = $state(false)
  const extras = $derived.by(() => {
    const said = (label: string, values: (string | number | null | undefined)[]) => {
      const set = [...new Set(values.filter((v) => v != null && v !== ''))]
      return set.length ? `${label}${set.join(' / ')}` : null
    }
    return [
      !dslr && said('gain ', plan.rows.map((r) => r.gain)),
      !dslr && said('offset ', plan.rows.map((r) => r.offset)),
      said('bin ', plan.rows.map((r) => r.binning)),
      said('', plan.rows.map((r) => (r.frameType === 'Light' ? null : r.frameType))),
    ]
      .filter(Boolean)
      .join(', ')
  })

  function blankRow(filter: string | null = null): SequenceRow {
    return { filter, exposureSeconds: 300, count: 25, gain: null, offset: null, binning: null, frameType: 'Light', enabled: true }
  }
  function addRow() {
    const last = plan.rows.at(-1)
    // Next filter in the wheel after the last row's, for quick LRGB entry.
    const next = last?.filter && filters.length ? filters[(filters.indexOf(last.filter) + 1) % filters.length] : (filters[0] ?? null)
    plan.rows.push(last ? { ...last, filter: next } : blankRow(next))
  }
  function moveRow(i: number, by: -1 | 1) {
    const j = i + by
    if (j < 0 || j >= plan.rows.length) return
    ;[plan.rows[i], plan.rows[j]] = [plan.rows[j], plan.rows[i]]
  }

  let fetching = $state(false)
  async function fromStellariumTarget() {
    fetching = true
    try {
      await act(async () => {
        const t = await fromStellarium(stellariumSettings.port)
        plan.target = { name: t.name, ra: formatRa(t.raHours), dec: formatDec(t.decDegrees), rotation: null }
      })
    } finally {
      fetching = false
    }
  }
  // The target planner's frame centre; a mosaic fills this target with panel 1 and adds the other panels after it.
  const frame = $derived(planner.frame)
  function fromPlanner() {
    if (!frame) return
    const [first, ...rest] = frame.panels
    plan.target = { ...first }
    if (rest.length) sequenceInbox.targets.push(...rest.map((t) => ({ ...t })))
  }
  function fromMount() {
    const m = nova.status?.mount
    if (m) plan.target = { name: plan.target?.name || 'Here', ra: formatRa(m.raHours), dec: formatDec(m.decDegrees), rotation: plan.target?.rotation ?? null }
  }

  // This target's live stack while it builds (it's saved and cleared when the target ends).
  const stack = $derived(
    plan.liveStack && progress?.state === 'Running' ? (nova.status?.liveStack?.stacks.find((s) => s.target === progress.name) ?? null) : null,
  )

  const stateClass = (s: string | undefined) =>
    s === 'Running' ? 'info' : s === 'Done' ? 'ok' : s === 'Skipped' || s === 'Stopped' ? 'danger' : 'muted'
</script>

<section class="card" class:current style:--tint={targetTint(index)}>
  <header>
    <span class="number">{index + 1}</span>
    {#if open && plan.target}
      <input class="name" placeholder="Target name, e.g. M 31" bind:value={plan.target.name} disabled={running} aria-label="Target name" />
      <span class="spacer"></span>
    {:else}
      <button class="title" aria-expanded={open} onclick={ontoggle}>
        <b>{title}</b>
        {#if when}<span class="muted when-text">{when}</span>{/if}
        {#if noPosition}<span class="warn when-text">no position yet</span>{/if}
      </button>
    {/if}
    {#if progress && progress.state !== 'Waiting'}
      <span class="badge {stateClass(progress.state)}" title={progress.note ?? ''}>{progress.state}</span>
    {/if}
    <span class="time" title="{totals.frames} frames">{duration(totals.seconds)}</span>
    {#if open && count > 1}
      <button class="icon" title="Move up" disabled={running || index === 0} onclick={() => onmove(-1)}>↑</button>
      <button class="icon" title="Move down" disabled={running || index === count - 1} onclick={() => onmove(1)}>↓</button>
      <button class="icon" title="Remove this target" disabled={running} onclick={onremove}>✕</button>
    {/if}
    <button class="link" aria-label="{open ? 'Close' : 'Change'} {title}" onclick={ontoggle}>{open ? 'Close' : 'Change'}</button>
  </header>
  {#if progress?.note}<p class="note muted">{progress.note}</p>{/if}

  {#if !open}
    <div class="chips">
      {#each plan.rows as row, i (i)}
        {#if row.enabled}
          {@const p = progress?.rows[i]}
          {@const missing = row.filter != null && filters.length > 0 && !filters.includes(row.filter)}
          <span class="chip" class:warn={missing} title={missing ? `${row.filter} isn't in your filter wheel` : undefined}>
            <b>{row.filter ?? 'No filter'}</b>
            {p ? `${p.done}/${p.count}` : row.count} × {row.exposureSeconds} s{p?.skipped ? ', skipped' : ''}
          </span>
        {/if}
      {:else}
        <span class="warn">No frames yet</span>
      {/each}
    </div>
  {:else}
  <div class="body">
  <h4>Where and when</h4>
  {#if count === 1}
    <label class="inline">
      <input type="checkbox" checked={!!plan.target} disabled={running} onchange={(e) => onpointing(e.currentTarget.checked)} />
      Go to a target (untick to image wherever the scope points)
    </label>
  {/if}
  {#if plan.target}
    <div class="grid where">
      <label>RA (J2000) <input class="mono" bind:value={plan.target.ra} placeholder="hh:mm:ss" disabled={running} /></label>
      <label>Dec (J2000) <input class="mono" bind:value={plan.target.dec} placeholder="±dd:mm:ss" disabled={running} /></label>
      <label
        class="rot"
        title="Camera angle for this framing (position angle of the frame's top, degrees from north through east). After centring, NOVA asks you to turn the camera to it. Empty: any angle."
        >Rotation (°)
        <input
          class="rotation"
          type="number"
          min="0"
          max="360"
          step="0.1"
          placeholder="any"
          value={plan.target.rotation ?? ''}
          disabled={running}
          oninput={(e) => (plan.target!.rotation = optional(e.currentTarget.value))}
        /></label
      >
      <div class="buttons">
        <button class="secondary small" disabled={running || fetching} onclick={fromStellariumTarget}>From Stellarium</button>
        <button class="secondary small" disabled={running || !nova.status?.mount?.connected} onclick={fromMount}>Mount position</button>
        <button
          class="secondary small"
          disabled={running || !frame}
          onclick={fromPlanner}
          title={frame
            ? `${frame.name}${frame.panels.length > 1 ? ` (${frame.panels.length}-panel mosaic: the other panels are added as targets)` : ''}, as framed in the Targets tab`
            : 'Frame a target in the Targets tab first'}>From target planner</button
        >
      </div>
    </div>
  {/if}

  <div class="grid when">
    <label title="Local time: wait until then before starting this target (empty: no wait)">
      Start after
      <TimeInput clearable value={plan.startAfter ?? null} disabled={running} onchange={(v) => (plan.startAfter = v)} />
    </label>
    <label title="Local time: move on to the next target then (empty: when its frames are done)">
      Stop at
      <TimeInput clearable value={plan.stopAt ?? null} disabled={running} onchange={(v) => (plan.stopAt = v)} />
    </label>
    <label title="Wait until the target is this high, and move on when it sinks below (empty: the horizon)">
      Min altitude (°)
      <input
        type="number"
        min="-10"
        max="89"
        value={plan.minAltitude ?? ''}
        disabled={running}
        oninput={(e) => (plan.minAltitude = optional(e.currentTarget.value))}
      />
    </label>
  </div>

  <h4 class="frames">
    Frames
    <span class="muted totals">{totals.frames} frames, {duration(totals.seconds)} of exposure</span>
    <span class="spacer"></span>
    {#if stack}<span class="muted totals" title={stack.lastRejected ? `Last left out: ${stack.lastRejected}` : ''}>{stack.frames} stacked{stack.rejected ? `, ${stack.rejected} left out` : ''}</span>{/if}
    <label
      class="stack-tick"
      title="Stack this target's light frames as they come, to watch it build up in the Image tab (Stack). Saved as FITS and PNG in its Stacked folder when the target ends; the frames are saved as usual."
    >
      <input type="checkbox" checked={plan.liveStack ?? false} disabled={running} onchange={(e) => (plan.liveStack = e.currentTarget.checked)} />
      Live stack
    </label>
    <ImagingPresets rows={plan.rows} order={plan.order} disabled={running} {onapply} />
  </h4>
  {#if applied}
    <p class="applied" role="status">
      <span class="what">{applied.all ? 'Every target now has the frames of' : 'Frames filled in from'} <b>{applied.name}</b></span>
      {#if count > 1 && !applied.all}<button class="secondary small" onclick={onapplyall}>Use for all targets</button>{/if}
      <button class="secondary small" onclick={onundo}>Undo</button>
      <button class="icon" title="Hide this" aria-label="Hide this" onclick={ondismiss}>✕</button>
    </p>
  {/if}
  <div class="table-wrap">
  <table>
    <thead>
      <tr>
        <th title="Include this row">On</th>
        <th>Filter</th>
        <th>Exposure (s)</th>
        <th>Count</th>
        {#if dslr}
          <th title="Empty: keep the camera's setting">ISO</th>
        {:else if more}
          <th title="Empty: keep the camera's setting">Gain</th>
          <th title="Empty: keep the camera's setting">Offset</th>
        {/if}
        {#if more}
          <th title="Empty: keep the camera's setting">Bin</th>
          <th>Type</th>
        {/if}
        <th>Time</th>
        {#if progress}<th>Done</th>{/if}
        <th></th>
      </tr>
    </thead>
    <tbody>
      {#each plan.rows as row, i (i)}
        {@const p = progress?.rows[i]}
        <tr class:off={!row.enabled}>
          <td><input type="checkbox" bind:checked={row.enabled} disabled={running} aria-label="Row {i + 1} on" /></td>
          <td>
            <select bind:value={row.filter} disabled={running} aria-label="Filter">
              <option value={null}>—</option>
              {#each filters as f (f)}<option value={f}>{f}</option>{/each}
              {#if row.filter && !filters.includes(row.filter)}<option value={row.filter}>{row.filter} (not in wheel)</option>{/if}
            </select>
          </td>
          <td><ExposureInput bind:value={row.exposureSeconds} speeds={nova.status?.camera?.shortExposures} disabled={running} ariaLabel="Exposure" /></td>
          <td>
            {#if running && p && progress && !['Done', 'Skipped', 'Stopped'].includes(progress.state)}
              <input
                class="live"
                type="number"
                step="1"
                min={p.done}
                value={p.count}
                disabled={!row.enabled}
                title="Change while it runs: more frames, or fewer (not below the {p.done} already taken)"
                onchange={(e) => oncount(i, Math.round(Number(e.currentTarget.value)))}
                aria-label="Count"
              />
            {:else}
              <input type="number" min="0" step="1" bind:value={row.count} disabled={running} aria-label="Count" />
            {/if}
          </td>
          {#if dslr}
            <td>
              <select value={row.iso ?? ''} disabled={running} onchange={(e) => (row.iso = e.currentTarget.value || null)} aria-label="ISO">
                <option value="">—</option>
                {#each isoChoices as choice (choice)}<option value={choice}>{choice}</option>{/each}
                {#if row.iso && !isoChoices.includes(row.iso)}<option value={row.iso}>{row.iso}</option>{/if}
              </select>
            </td>
          {:else if more}
            <td>
              <input
                type="number"
                value={row.gain ?? ''}
                disabled={running}
                oninput={(e) => (row.gain = optional(e.currentTarget.value))}
                aria-label="Gain"
              />
            </td>
            <td>
              <input
                type="number"
                value={row.offset ?? ''}
                disabled={running}
                oninput={(e) => (row.offset = optional(e.currentTarget.value))}
                aria-label="Offset"
              />
            </td>
          {/if}
          {#if more}
            <td>
              <input
                type="number"
                min="1"
                max="8"
                value={row.binning ?? ''}
                disabled={running}
                oninput={(e) => (row.binning = optional(e.currentTarget.value))}
                aria-label="Binning"
              />
            </td>
            <td>
              <select bind:value={row.frameType} disabled={running} aria-label="Frame type">
                {#each frameTypes as t (t)}<option>{t}</option>{/each}
              </select>
            </td>
          {/if}
          <td class="mono muted nowrap">{duration((row.count || 0) * (row.exposureSeconds || 0))}</td>
          {#if progress}<td class="mono">{#if p}{p.done}/{p.count}{p.skipped ? ' skipped' : ''}{/if}</td>{/if}
          <td class="row-buttons">
            <button class="icon" title="Move up" disabled={running} onclick={() => moveRow(i, -1)}>↑</button>
            <button class="icon" title="Move down" disabled={running} onclick={() => moveRow(i, 1)}>↓</button>
            <button class="icon" title="Remove" disabled={running} onclick={() => plan.rows.splice(i, 1)}>✕</button>
          </td>
        </tr>
      {/each}
    </tbody>
  </table>
  </div>
  <div class="row">
    <button class="secondary small" disabled={running} onclick={addRow}>+ Row</button>
    <button class="link" aria-expanded={more} onclick={() => (more = !more)}
      >{more ? 'Hide' : 'Show'} {dslr ? 'bin and type' : 'gain, offset, bin and type'}{!more && extras ? ` (${extras})` : ''}</button
    >
    <label class="inline">
      Order
      <select bind:value={plan.order} disabled={running}>
        <option value="ByRow">Row by row</option>
        <option value="Cycle">Cycle (one of each in turn)</option>
      </select>
    </label>
  </div>
  </div>
  {/if}
</section>

<style>
  /* Each target in its own colour, down the side and behind its name, so where one ends and the next starts is plain. */
  .card {
    min-width: 0;
    border: 1px solid color-mix(in srgb, var(--tint) 45%, var(--panel-border));
    border-left: 6px solid var(--tint);
    border-radius: var(--radius);
    background: color-mix(in srgb, var(--text) 3%, transparent);
  }
  .card.current {
    outline: 1px solid var(--info);
    outline-offset: 2px;
  }
  header {
    display: flex;
    align-items: center;
    gap: 10px;
    min-height: 32px;
    padding: 6px 12px;
    background: color-mix(in srgb, var(--tint) 16%, transparent);
  }
  .number {
    width: 22px;
    height: 22px;
    border-radius: 50%;
    display: grid;
    place-items: center;
    font-size: var(--fs-label);
    font-weight: 700;
    background: var(--tint);
    color: #111;
    flex: none;
  }
  .title {
    all: unset;
    flex: 1;
    min-width: 0;
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    gap: 2px 14px;
    font-size: 16px;
    cursor: pointer;
  }
  .title:focus-visible {
    outline: 2px solid var(--accent);
  }
  .title b {
    font-weight: 600;
    overflow-wrap: anywhere;
  }
  .when-text {
    font-size: var(--fs-label);
  }
  .warn {
    color: var(--warn);
  }
  .time {
    font-size: var(--fs-body);
    font-weight: 600;
    white-space: nowrap;
  }
  .link {
    background: none;
    border: none;
    padding: 2px 4px;
    font-size: var(--fs-label);
    font-weight: normal;
    color: var(--accent);
  }
  .chips {
    display: flex;
    flex-wrap: wrap;
    gap: 6px;
    padding: 9px 12px 10px 44px;
    font-size: var(--fs-label);
  }
  .chip {
    padding: 2px 9px;
    border-radius: 99px;
    background: var(--input);
    color: var(--muted);
  }
  .chip b {
    font-weight: 600;
    color: var(--text);
  }
  .chip.warn,
  .chip.warn b {
    color: var(--warn);
  }
  .body {
    display: grid;
    gap: 8px;
    padding: 12px 14px 14px;
  }
  .name {
    flex: 1 1 320px;
    min-width: 80px;
    max-width: 320px;
    font-weight: 600;
  }
  .applied {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 8px;
    margin: 0;
    padding: 5px 8px;
    border-radius: var(--radius);
    background: var(--input);
    font-size: var(--fs-label);
  }
  .applied .what {
    flex: 1;
  }
  .nowrap {
    white-space: nowrap;
  }
  .note {
    margin: 8px 14px 0;
    font-size: var(--fs-label);
  }
  .grid {
    display: grid;
    gap: 8px;
    align-items: end;
  }
  .where,
  .when {
    display: flex;
    flex-wrap: wrap;
    align-items: end;
  }
  .where label {
    flex: 1 1 140px;
  }
  .where label.rot {
    flex: 0 1 100px;
  }
  .when label {
    flex: 0 1 150px;
  }
  .table-wrap {
    overflow-x: auto;
  }
  label {
    display: grid;
    gap: 2px;
    font-size: var(--fs-label);
    color: var(--muted);
  }
  label input,
  label select {
    color: var(--text);
  }
  label.inline {
    display: flex;
    align-items: center;
    gap: 6px;
    font-size: var(--fs-body);
    color: var(--text);
  }
  h4 {
    display: flex;
    align-items: center;
    gap: 10px;
    margin: 0;
    font-size: var(--fs-label);
    font-weight: 600;
    color: var(--text);
  }
  h4.frames {
    margin-top: 6px;
    padding-top: 12px;
    border-top: 1px solid color-mix(in srgb, var(--text) 10%, transparent);
  }
  .totals {
    font-weight: normal;
  }
  .stack-tick {
    display: inline-flex;
    align-items: center;
    gap: 4px;
    font-weight: normal;
    cursor: pointer;
  }
  .buttons {
    display: flex;
    gap: 6px;
  }
  .small {
    font-size: var(--fs-label);
  }
  table {
    border-collapse: collapse;
    font-size: var(--fs-body);
  }
  th {
    text-align: left;
    font-weight: normal;
    font-size: var(--fs-small);
    color: var(--muted);
    padding: 2px 4px;
  }
  td {
    padding: 2px 4px;
  }
  th,
  td {
    padding-right: 14px;
  }
  td input[type='number'],
  td :global(input.mono) {
    width: 72px;
  }
  tr.off td {
    opacity: 0.45;
  }
  input.live {
    border-color: var(--accent);
  }
  .row-buttons {
    white-space: nowrap;
  }
  .icon {
    padding: 1px 6px;
    background: none;
    border: 1px solid var(--panel-border);
    color: var(--muted);
  }
  .row {
    flex-wrap: wrap;
    display: flex;
    align-items: center;
    gap: 14px;
  }
  .spacer {
    flex: 1;
  }
</style>
