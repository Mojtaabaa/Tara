<script setup lang="ts">
export interface RuleConditionNode {
  type: 'condition' | 'group'
  groupOperator?: string
  not?: boolean
  children?: RuleConditionNode[]
  field?: string
  operator?: string
  value?: string | null
  value2?: string | null
  values?: string[] | null
  timeZone?: string | null
}

const props = withDefaults(defineProps<{ node: RuleConditionNode; depth?: number }>(), { depth: 0 })

const fields = [
  'country', 'region', 'language', 'device', 'browser', 'os', 'user_agent', 'ip', 'trusted_network',
  'date', 'time', 'day_of_week', 'business_hours', 'referrer_domain',
  'utm_source', 'utm_medium', 'utm_campaign',
  'query.<name>', 'header.<name>',
]
const operators = [
  'equals', 'not_equals', 'contains', 'not_contains', 'starts_with', 'ends_with',
  'in', 'not_in', 'gt', 'lt', 'between', 'cidr_match', 'exists', 'not_exists',
]
const timeZones = ['UTC', 'Asia/Tehran', 'Asia/Dubai', 'Europe/London', 'Europe/Berlin', 'America/New_York', 'America/Los_Angeles', 'Asia/Tokyo']
const { t } = useI18n()

function isGroup(node: RuleConditionNode) {
  return node.type === 'group'
}

function addCondition(parent: RuleConditionNode) {
  if (!parent.children) parent.children = []
  parent.children.push({ type: 'condition', field: 'country', operator: 'equals', value: '' })
}

function addGroup(parent: RuleConditionNode) {
  if (!parent.children) parent.children = []
  parent.children.push({
    type: 'group',
    groupOperator: 'and',
    not: false,
    children: [{ type: 'condition', field: 'country', operator: 'equals', value: '' }],
  })
}

function removeChild(parent: RuleConditionNode, index: number) {
  if (props.depth === 0 && parent.children?.length === 1) return
  parent.children?.splice(index, 1)
}

function toggleType(node: RuleConditionNode) {
  if (node.type === 'group') {
    node.type = 'condition'
    node.field = 'country'
    node.operator = 'equals'
    node.value = ''
    node.children = undefined
    node.groupOperator = undefined
    node.not = undefined
  }
  else {
    node.type = 'group'
    node.groupOperator = 'and'
    node.not = false
    node.children = [{ type: 'condition', field: 'country', operator: 'equals', value: '' }]
    node.field = undefined
    node.operator = undefined
    node.value = undefined
    node.value2 = undefined
    node.values = undefined
    node.timeZone = undefined
  }
}

function needsValue(operator?: string) {
  return operator !== 'exists' && operator !== 'not_exists'
}

function needsTwoValues(operator?: string) {
  return operator === 'between'
}

function needsList(operator?: string) {
  return operator === 'in' || operator === 'not_in'
}

function needsTimeZone(field?: string) {
  return ['date', 'time', 'day_of_week', 'business_hours'].includes(field ?? '')
}

function listText(node: RuleConditionNode, event: Event) {
  const value = (event.target as HTMLInputElement).value
  node.values = value.split(',').map(item => item.trim()).filter(Boolean)
}

function listValue(node: RuleConditionNode) {
  return (node.values ?? []).join(', ')
}
</script>

<template>
  <div class="rule-node" :class="{ 'rule-nested': depth > 0 }" :data-testid="depth === 0 ? 'rule-root-level' : 'rule-nested-group'">
    <template v-if="isGroup(node)">
      <div class="d-flex flex-wrap align-center ga-2 mb-2">
        <VSelect
          v-model="node.groupOperator"
          :items="['and', 'or']"
          :label="t('links.l3.rules.groupOperator')"
          density="compact"
          hide-details
          style="max-width: 140px"
          :data-testid="depth === 0 ? 'rule-group-operator' : undefined"
        />
        <VCheckbox v-model="node.not" :label="t('links.l3.rules.not')" density="compact" hide-details />
        <VSpacer />
        <VBtn size="small" variant="tonal" prepend-icon="ri-add-line" :disabled="depth >= 6" data-testid="rule-add-condition" @click="addCondition(node)">
          {{ t('links.l3.rules.addCondition') }}
        </VBtn>
        <VBtn size="small" variant="tonal" prepend-icon="ri-folder-add-line" :disabled="depth >= 3" data-testid="rule-add-group" @click="addGroup(node)">
          {{ t('links.l3.rules.addGroup') }}
        </VBtn>
      </div>
      <div
        v-for="(child, index) in node.children ?? []"
        :key="index"
        class="mb-2"
      >
        <div class="d-flex align-start ga-2">
          <div class="flex-grow-1">
            <RuleConditionEditor :node="child" :depth="depth + 1" />
          </div>
          <VBtn
            v-if="!(depth === 0 && (node.children?.length ?? 0) <= 1)"
            size="small"
            variant="text"
            color="error"
            icon="ri-close-line"
            :data-testid="`rule-remove-child-${depth}-${index}`"
            @click="removeChild(node, index)"
          />
        </div>
      </div>
    </template>
    <template v-else>
      <div class="d-flex flex-wrap align-center ga-2">
        <VSelect
          v-model="node.field"
          :items="fields"
          :label="t('links.l3.rules.field')"
          density="compact"
          hide-details
          style="max-width: 190px"
          data-testid="rule-condition-field"
        />
        <VSelect
          v-model="node.operator"
          :items="operators"
          :label="t('links.l3.rules.operator')"
          density="compact"
          hide-details
          style="max-width: 170px"
          data-testid="rule-condition-operator"
        />
        <VTextField
          v-if="needsList(node.operator)"
          :model-value="listValue(node)"
          :label="t('links.l3.rules.valuesComma')"
          density="compact"
          hide-details
          dir="ltr"
          style="max-width: 220px"
          data-testid="rule-condition-values"
          @input="listText(node, $event)"
        />
        <VTextField
          v-else-if="needsValue(node.operator)"
          v-model="node.value"
          :label="needsTwoValues(node.operator) ? t('links.l3.rules.valueFrom') : t('links.l3.rules.value')"
          density="compact"
          hide-details
          dir="ltr"
          style="max-width: 190px"
          data-testid="rule-condition-value"
        />
        <VTextField
          v-if="needsTwoValues(node.operator)"
          v-model="node.value2"
          :label="t('links.l3.rules.valueTo')"
          density="compact"
          hide-details
          dir="ltr"
          style="max-width: 190px"
          data-testid="rule-condition-value2"
        />
        <VSelect
          v-if="needsTimeZone(node.field)"
          v-model="node.timeZone"
          :items="timeZones"
          :label="t('links.l3.rules.timeZone')"
          density="compact"
          hide-details
          style="max-width: 190px"
          data-testid="rule-condition-timezone"
        />
        <VBtn size="small" variant="text" color="secondary" @click="toggleType(node)">{{ t('links.l3.rules.makeGroup') }}</VBtn>
      </div>
    </template>
  </div>
</template>

<style scoped>
.rule-nested {
  border-inline-start: 2px solid rgba(var(--v-border-color), var(--v-border-opacity));
  padding-inline-start: 12px;
  padding-top: 4px;
}
</style>
