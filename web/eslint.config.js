import js from '@eslint/js'
import svelte from 'eslint-plugin-svelte'
import tseslint from 'typescript-eslint'

export default tseslint.config(
  { ignores: ['.svelte-kit', 'build', 'node_modules', 'playwright-report', 'test-results', 'src/lib/server/schema.d.ts'] },
  js.configs.recommended,
  tseslint.configs.recommended,
  svelte.configs.recommended,
  { files: ['**/*.svelte', '**/*.svelte.ts'], languageOptions: { parserOptions: { parser: tseslint.parser } } },
  // svelte-check knows the browser's names; this rule does not.
  { rules: { 'no-undef': 'off' } },
)
