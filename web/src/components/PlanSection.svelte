<script lang="ts">
  import type { Snippet } from 'svelte'

  /** Settings for the whole night, as one line saying what they are until opened to change them. */
  let { title, summary, open, ontoggle, children }: {
    title: string
    summary: string
    open: boolean
    ontoggle: () => void
    children: Snippet
  } = $props()
</script>

<section class="fold">
  <button class="head" aria-expanded={open} onclick={ontoggle}>
    <span class="chevron" class:closed={!open} aria-hidden="true">▾</span>
    <b>{title}</b>
    <span class="summary">{open ? '' : summary}</span>
    <span class="action">{open ? 'Close' : 'Change'}</span>
  </button>
  {#if open}<div class="body">{@render children()}</div>{/if}
</section>

<style>
  .fold {
    border: 1px solid color-mix(in srgb, var(--text) 8%, transparent);
    border-radius: var(--radius);
  }
  .head {
    all: unset;
    box-sizing: border-box;
    width: 100%;
    display: flex;
    align-items: baseline;
    gap: 10px;
    padding: 9px 12px;
    font-size: var(--fs-body);
    cursor: pointer;
  }
  .head:hover {
    background: rgb(255 255 255 / 0.03);
  }
  .head:focus-visible {
    outline: 2px solid var(--accent);
  }
  .chevron {
    flex: none;
    font-size: var(--fs-tiny);
    transition: transform 0.15s;
  }
  .chevron.closed {
    transform: rotate(-90deg);
  }
  b {
    flex: none;
    width: 118px;
    font-weight: 600;
  }
  .summary {
    flex: 1;
    min-width: 0;
    font-size: var(--fs-label);
    line-height: 1.45;
    color: var(--muted);
  }
  .action {
    font-size: var(--fs-label);
    color: var(--accent);
  }
  .body {
    padding: 4px 12px 14px 33px;
  }
  @media (max-width: 700px) {
    .head {
      flex-wrap: wrap;
      row-gap: 2px;
    }
    b {
      flex: 1;
    }
    .summary {
      order: 1;
      flex-basis: 100%;
      padding-left: 21px;
    }
    .summary:empty {
      display: none;
    }
    .body {
      padding-left: 12px;
    }
  }
</style>
