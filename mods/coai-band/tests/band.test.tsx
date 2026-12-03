import { expect, test } from 'claude-code/testing'

const BAND = {
  plugin: 'coai-band',
  component: 'AbovePrompt',
  requestId: 'band',
  props: {
    hasSurvey: false,
    isCollapsed: false,
    isWorking: false,
    maxRows: 12,
    bodyColumns: 80,
    scroll: { offset: 0, bodyRows: 11 },
    view: {},
  },
} as const

const SURFACES = ['terminal', 'desktop'] as const

test('the skeleton draws one line above the prompt on each surface', async ($, on) => {
  on('ui.render', async ($$, e) => {
    const { Text } = $$.ui.resolve(e)
    return <Text>engine</Text>
  })
  for (const surface of SURFACES) {
    const ui = await $.ui.mount({ ...BAND, surface })
    expect((await ui.find({ type: 'Text', text: 'coai band (skeleton)' }))?.text).toBe('coai band (skeleton)')
    expect((await ui.find({ type: 'Text', text: 'engine' }))?.text).toBe('engine') // what the chain draws stays under the band
    await ui.unmount()
  }
})

test('a survey draws no band', async ($) => {
  const ui = await $.ui.mount({ ...BAND, surface: 'terminal', props: { ...BAND.props, hasSurvey: true } })
  expect(await ui.find({ type: 'Text', text: 'coai band (skeleton)' })).toBeUndefined()
  await ui.unmount()
})
