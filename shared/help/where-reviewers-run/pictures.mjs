/** Reviews › Stages: what a code reviewer gets. */
export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');

  return {
    choice: {
      html: kit.settings('reviews/stages', { settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS } },
        { then: "document.documentElement.style.colorScheme = 'dark'; const field = document.querySelector('[data-setting=\"codeWorkspace\"]').closest('.field'); field.id = 'shown'; field.style.margin = '24px 0';" }),
      width: 760, height: 900, cut: '#shown',
    },
  };
}
