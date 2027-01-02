/** Reviews › Limits at its first values. */
export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');

  return {
    limits: {
      html: kit.settings('reviews/limits', { settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS } },
        { then: "document.documentElement.style.colorScheme = 'dark'; document.querySelector('#cpane-reviews .tabs')?.remove();" }),
      width: 760, height: 500, cut: '#cpane-reviews-limits',
    },
  };
}
