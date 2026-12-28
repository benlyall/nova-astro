<script lang="ts">
  import { api } from '../lib/api'
  import { ask } from '../lib/confirm.svelte'
  import { duration, enabledTotals } from '../lib/plan'
  import { act } from '../lib/state.svelte'
  import type { ImagingPreset, SequenceRow } from '../lib/types'

  /** Fills in a target's frames from a saved preset, or saves them as one. */
  let { rows, order, disabled, onapply }: {
    rows: SequenceRow[]
    order: ImagingPreset['order']
    disabled: boolean
    onapply: (preset: ImagingPreset) => void
  } = $props()

  let wrap = $state<HTMLElement | null>(null)
  let open = $state(false)
  let presets = $state.raw<ImagingPreset[] | null>(null)
  let naming = $state(false)
  let name = $state('')
  let busy = $state(false)
  // A question about deleting one is outside the menu: answering it mustn't close the menu.
  let asking = false

  const replaces = $derived((presets ?? []).some((p) => p.name.toLowerCase() === name.trim().toLowerCase()))
  const summary = (p: ImagingPreset) =>
    p.rows
      .filter((r) => r.enabled)
      .map((r) => `${r.filter ?? 'No filter'} ${r.count} × ${r.exposureSeconds} s`)
      .join(', ')

  const load = () => act(async () => void (presets = await api.imagingPresets()))
  function toggle() {
    if (open) return close()
    open = true
    void load()
  }
  function close() {
    open = false
    naming = false
    name = ''
  }
  async function save(e: SubmitEvent) {
    e.preventDefault()
    if (!name.trim() || busy) return
    busy = true
    if (await act(() => api.saveImagingPreset({ name: name.trim(), rows: $state.snapshot(rows), order }))) close()
    busy = false
  }
  async function remove(preset: ImagingPreset) {
    asking = true
    const yes = await ask(`Delete the preset "${preset.name}"?`, { confirm: 'Delete', danger: true })
    setTimeout(() => (asking = false))
    if (yes && (await act(() => api.deleteImagingPreset(preset.name)))) await load()
  }
  const focus = (node: HTMLInputElement) => node.focus()
</script>

<svelte:window
  onclick={(e) => {
    // The path as it was when clicked: what was clicked may be gone from the menu by now.
    if (open && !asking && wrap && !e.composedPath().includes(wrap)) close()
  }}
  onkeydown={(e) => {
    if (e.key === 'Escape' && open && !asking) close()
  }}
/>

<div class="wrap" bind:this={wrap}>
  <button class="secondary small" {disabled} aria-haspopup="menu" aria-expanded={open} onclick={toggle}
    title="Fill in these frames from a preset, or save them as one">Preset ▾</button
  >
  {#if open}
    <div class="menu panel over" role="menu">
      {#each presets ?? [] as p (p.name)}
        <div class="line">
          <button role="menuitem" class="item" onclick={() => (onapply(p), close())}>
            <span class="head"><b>{p.name}</b><span class="muted">{duration(enabledTotals(p.rows).seconds)}</span></span>
            <span class="muted what">{summary(p)}</span>
          </button>
          <button class="delete" title="Delete this preset" aria-label="Delete the preset {p.name}" onclick={() => remove(p)}>✕</button>
        </div>
      {:else}
        <p class="muted none">{presets ? 'No presets yet. Set up the frames you like, then save them here to use on other targets.' : 'Loading…'}</p>
      {/each}
      <hr />
      {#if naming}
        <form onsubmit={save}>
          <input bind:value={name} maxlength="60" placeholder="e.g. LRGB broadband" aria-label="Preset name" use:focus />
          <button class="small" disabled={!name.trim() || busy}>{replaces ? 'Replace' : 'Save'}</button>
        </form>
      {:else}
        <button role="menuitem" class="item" onclick={() => (naming = true)}>Save these frames as a preset…</button>
      {/if}
    </div>
  {/if}
</div>

<style>
  .wrap {
    position: relative;
    color: var(--text);
    font-weight: normal;
  }
  .small {
    font-size: var(--fs-label);
    white-space: nowrap;
  }
  .menu {
    position: absolute;
    right: 0;
    top: calc(100% + 4px);
    z-index: 5;
    width: min(420px, 84vw);
    padding: 6px;
    display: grid;
    gap: 2px;
    box-shadow: 0 8px 24px rgb(0 0 0 / 0.4);
  }
  .line {
    display: flex;
    align-items: center;
  }
  .item {
    all: unset;
    box-sizing: border-box;
    flex: 1;
    min-width: 0;
    display: grid;
    gap: 2px;
    padding: 7px 10px;
    border-radius: var(--radius);
    font-size: var(--fs-body);
    cursor: pointer;
  }
  .item:hover,
  .item:focus-visible {
    background: rgb(255 255 255 / 0.08);
  }
  .head {
    display: flex;
    justify-content: space-between;
    gap: 10px;
  }
  .head b {
    font-weight: 600;
    overflow-wrap: anywhere;
  }
  .head .muted {
    flex: none;
    font-size: var(--fs-label);
  }
  .what {
    font-size: var(--fs-small);
  }
  .delete {
    flex: none;
    padding: 6px 10px;
    background: none;
    border: none;
    color: var(--muted);
  }
  .none {
    margin: 6px 10px;
    font-size: var(--fs-label);
  }
  hr {
    width: 100%;
    margin: 4px 0;
    border: 0;
    border-top: 1px solid var(--panel-border);
  }
  form {
    display: flex;
    gap: 6px;
    padding: 4px;
  }
  form input {
    flex: 1;
    min-width: 0;
  }
</style>
