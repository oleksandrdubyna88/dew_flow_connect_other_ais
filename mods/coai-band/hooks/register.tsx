import type { Register } from 'claude-code'

// The skeleton of the coai band (E3 s1 t2): one dim line above the prompt, so that a session shows the mod is loaded. The band
// of story s2 replaces the line; it never replaces what the rest of the chain draws, which stays under it.
export const SKELETON_LINE = 'coai band (skeleton)'

export const register: Register = on => {
  on('ui.render', { component: 'AbovePrompt' }, async ($, e, next) => {
    const below = await next(e)
    if (e.props.hasSurvey) {
      return below
    }
    const { Box, Text } = $.ui.resolve(e)
    return (
      <Box flexDirection="column">
        <Text dimColor>{SKELETON_LINE}</Text>
        {below ? below : null}
      </Box>
    )
  })
}
