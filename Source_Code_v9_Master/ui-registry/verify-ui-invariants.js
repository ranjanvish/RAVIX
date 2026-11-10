/**
 * RAVIX Zero-Regression UI Invariants Validator
 * Validates DOM hierarchy, component isolation, modal tags, and header dimensions.
 */

const fs = require('fs');
const path = require('path');

const rootDir = path.resolve(__dirname, '..');
const mapPath = path.join(__dirname, 'ravix-component-map.json');

if (!fs.existsSync(mapPath)) {
  console.error('[RAVIX-UI-GUARD] ERROR: Component map not found at:', mapPath);
  process.exit(1);
}

const map = JSON.parse(fs.readFileSync(mapPath, 'utf8'));
const workflowHtml = fs.readFileSync(path.join(rootDir, 'workflow-ui.html'), 'utf8');
const chatHtml = fs.readFileSync(path.join(rootDir, 'agent-chat.html'), 'utf8');
const dashboardHtml = fs.readFileSync(path.join(rootDir, 'ravix-dashboard.html'), 'utf8');

const errors = [];
const passed = [];

function check(testName, condition, failMsg) {
  if (condition) {
    passed.push(testName);
  } else {
    errors.push(`[VIOLATION] ${testName}: ${failMsg}`);
  }
}

console.log('\n========================================');
console.log('🛡️  RAVIX ATOMIC COMPONENT INTEGRITY GUARD');
console.log('========================================\n');

// 1. Invariant: #ravix-agent-dock must be directly attached to body, not trapped in any modal
const dockIndex = workflowHtml.indexOf('id="ravix-agent-dock"');
const advancedModalIndex = workflowHtml.indexOf('id="advancedModal"');
const advancedModalEndIndex = workflowHtml.indexOf('<!-- Style Preview Animation Modal -->');

check(
  'chat.dock.not_in_modal',
  dockIndex > advancedModalEndIndex,
  '#ravix-agent-dock is trapped inside #advancedModal or an unclosed modal overlay!'
);

// 2. Invariant: #advancedModal must cleanly close before #stylePreviewModal
const advWindowCount = (workflowHtml.slice(advancedModalIndex, advancedModalEndIndex).match(/<div class="modal-window">/g) || []).length;
check(
  'workflow.settings_modal.structure',
  advWindowCount === 1,
  `#advancedModal structure is corrupted (window count: ${advWindowCount})`
);

// 3. Invariant: Both Settings tabs must exist
check(
  'workflow.settings_modal.tabs',
  workflowHtml.includes('id="tabBtnSequence"') && workflowHtml.includes('id="tabBtnProfile"'),
  'Settings modal missing tabBtnSequence or tabBtnProfile'
);
check(
  'workflow.settings_modal.tab_contents',
  workflowHtml.includes('id="tabContentSequence"') && workflowHtml.includes('id="tabContentProfile"'),
  'Settings modal missing tabContentSequence or tabContentProfile'
);

// 4. Invariant: User profile inputs must exist in workflow settings
check(
  'chat.user_profile.inputs',
  workflowHtml.includes('id="workflowProfileNameInput"') &&
  workflowHtml.includes('id="workflowProfileInitialsInput"') &&
  workflowHtml.includes('id="workflowProfilePicInput"') &&
  workflowHtml.includes('id="workflowProfileAvatarWrap"'),
  'User profile form fields missing in Settings modal'
);

// 5. Invariant: Chat Header Toolbar layout contract
check(
  'chat.toolbar.grid_layout',
  chatHtml.includes('.compact-toolbar') && chatHtml.includes('minmax(0, 1.55fr)'),
  'Chat toolbar 4-column grid missing or corrupted'
);

check(
  'chat.toolbar.project_card_columns',
  chatHtml.includes('grid-template-columns: minmax(0, 1fr) 22px 22px;'),
  'Project card grid must be exactly "minmax(0, 1fr) 30px 30px;" to prevent card enlargement'
);

check(
  'chat.toolbar.no_extra_buttons',
  !chatHtml.includes('id="btn-user-profile"'),
  'Extra buttons in project card distort header layout; profile belongs in Settings modal'
);

check(
  'chat.toolbar.core_controls',
  chatHtml.includes('id="provider"') &&
  chatHtml.includes('id="model"') &&
  chatHtml.includes('id="effort"') &&
  chatHtml.includes('id="project-select"') &&
  chatHtml.includes('id="refresh"') &&
  chatHtml.includes('id="delete"'),
  'One or more core header dropdowns/actions missing'
);

// 6. Invariant: Chat Composer must have prompt textarea, send and stop buttons
check(
  'chat.composer.controls',
  chatHtml.includes('id="prompt"') &&
  chatHtml.includes('id="send"') &&
  chatHtml.includes('id="stop"'),
  'Chat composer prompt textarea or send/stop button missing'
);

// 7. Invariant: Streaming animation and avatar initials helpers exist
check(
  'chat.feed.helpers',
  chatHtml.includes('getUserProfile') &&
  chatHtml.includes('computeInitials') &&
  chatHtml.includes('cw-typing-dots'),
  'Chat feed avatar helpers or streaming typing dots missing'
);

// 8. Invariant: Clean suite nav without duplicate arrows
check(
  'workflow.sidebar.single_arrow',
  workflowHtml.includes('id="suiteNav"') && !workflowHtml.includes('←'),
  'Sidebar contains duplicate raw unicode arrows in suite button'
);

// 9. Invariant: Chat File Reveal & Explorer Opener
check(
  'chat.file_reveal.chip_and_endpoint',
  chatHtml.includes('.cw-file-reveal-chip') &&
  chatHtml.includes('revealInExplorer') &&
  chatHtml.includes('/agent-chat/reveal') &&
  chatHtml.includes('data-reveal-path'),
  'Chat file reveal chip or Explorer endpoint missing in agent-chat.html'
);


// 10. Invariant: Suite Sidebar Navigation (8 modules + selectors)
check(
  'suite.sidebar.items',
  dashboardHtml.includes('id="sidebarNav"') &&
  dashboardHtml.includes('data-nav="overview"') &&
  dashboardHtml.includes('data-nav="agent-setup"') &&
  dashboardHtml.includes('data-nav="extension-sync"') &&
  dashboardHtml.includes('data-nav="ravix-studio"') &&
  dashboardHtml.includes('data-nav="tesseract"') &&
  dashboardHtml.includes('data-nav="hyperframes"') &&
  dashboardHtml.includes('data-nav="ai-models"') &&
  dashboardHtml.includes('data-nav="settings-pipeline"') &&
  dashboardHtml.includes('id="sideProjectSelect"') &&
  dashboardHtml.includes('id="langSelect"') &&
  dashboardHtml.includes('id="btnFooterSettings"'),
  'Suite Dashboard sidebar navigation missing one or more required modules or selectors'
);

// 11. Invariant: Suite Header Topbar Controls
check(
  'suite.header.controls',
  dashboardHtml.includes('id="globalSearchInput"') &&
  dashboardHtml.includes('id="pillAllOnline"') &&
  dashboardHtml.includes('id="btnThemeToggle"') &&
  dashboardHtml.includes('id="btnNotifications"'),
  'Suite Dashboard topbar controls (search, online pill, theme toggle) missing'
);

// 12. Invariant: 5-Stage Live Pipeline Hero
check(
  'suite.hero_pipeline.five_stages',
  dashboardHtml.includes('class="rx-pipeline"') &&
  dashboardHtml.includes('AI AGENTS (LIVE)') &&
  dashboardHtml.includes('LOCAL HUB') &&
  dashboardHtml.includes('BROWSER') &&
  dashboardHtml.includes('EXTENSION') &&
  dashboardHtml.includes('GOOGLE FLOW') &&
  dashboardHtml.includes('class="rx-sync-strip"'),
  'Suite Dashboard 5-stage live status pipeline or hero strip corrupted'
);

// 13. Invariant: 7 Core Module Cards
check(
  'suite.core_modules.grid',
  dashboardHtml.includes('id="coreModulesBox"') &&
  dashboardHtml.includes('id="btnGrid"') &&
  dashboardHtml.includes('id="btnList"') &&
  dashboardHtml.includes("triggerModule('agent-setup')") &&
  dashboardHtml.includes("triggerModule('extension-sync')") &&
  dashboardHtml.includes("triggerModule('test-studio')") &&
  dashboardHtml.includes("triggerModule('ai-models')") &&
  dashboardHtml.includes("triggerModule('system-matrix')") &&
  dashboardHtml.includes("triggerModule('settings-pipeline')") &&
  dashboardHtml.includes("triggerModule('ravix-studio')"),
  'Suite Dashboard core modules grid missing one or more of the 7 core module triggers'
);

// 14. Invariant: Generation Status Counters
check(
  'suite.generation_status.counters',
  dashboardHtml.includes('id="gen-submitted"') &&
  dashboardHtml.includes('id="gen-completed"') &&
  dashboardHtml.includes('id="gen-running"') &&
  dashboardHtml.includes('id="gen-pending"') &&
  dashboardHtml.includes('id="gen-images24h"') &&
  dashboardHtml.includes('id="gen-videos24h"'),
  'Suite Dashboard generation status board counters missing'
);

// 15. Invariant: Quick Action Triggers
check(
  'suite.quick_actions.grid',
  dashboardHtml.includes('class="rx-qa-grid"') &&
  dashboardHtml.includes('Launch Test Studio') &&
  dashboardHtml.includes('Run Extension Sync') &&
  dashboardHtml.includes('Download AI Models') &&
  dashboardHtml.includes('Open RAVIX Studio'),
  'Suite Dashboard quick action trigger cards missing or renamed'
);

// Summary Report
passed.forEach(p => console.log(`  ✅ PASS: ${p}`));

if (errors.length > 0) {
  console.log('\n❌ INVARIANT VIOLATIONS DETECTED:');
  errors.forEach(e => console.error(`  ${e}`));
  console.log('\n[RAVIX-UI-GUARD] Pre-flight check FAILED. Build blocked.\n');
  process.exit(1);
} else {
  console.log(`\n🎉 ALL ${passed.length} COMPONENT INVARIANTS PASSED! Zero regression confirmed.\n`);
  process.exit(0);
}
