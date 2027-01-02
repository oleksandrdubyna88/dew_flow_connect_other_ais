/** Reviews › Roles & prompts with one role that a person wrote. */
export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const own = { id: 'RequirementsWeWrote', name: 'Requirements we wrote', stage: 'result', programmingTask: false, active: true, prompts: [{ id: 'requirements-we-wrote-general', label: 'General', purpose: 'Every requirement, one by one' }] };
  const roles = {
    rows: [own], serverVersion: '3.6.0', perSide: false, stranded: [],
    texts: { 'requirements-we-wrote-general': 'Read the document against the list of requirements at its end.\nFor each requirement say whether the document meets it, and quote the sentence.\nReport every requirement that it misses or only half meets.' },
  };

  return {
    role: {
      html: kit.settings('reviews/roles', { settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS }, roles },
        { then: "document.documentElement.style.colorScheme = 'dark'; for (const role of document.querySelectorAll('.role-stage details.role')) { role.open = role.dataset.id === 'RequirementsWeWrote'; } const stage = [...document.querySelectorAll('.role-stage')].find((one) => one.textContent.includes('Requirements we wrote') || one.querySelector('[data-id=\"RequirementsWeWrote\"]')); stage.id = 'shown'; stage.style.marginTop = '40px';" }),
      width: 900, height: 2400, cut: '#shown',
    },
  };
}
