import "./CompactChatToolbar.css";

const AGENTS = [
  { id: "codex", name: "Codex" },
  { id: "antigravity", name: "Antigravity" },
  { id: "claude", name: "Claude" },
];

const BRANDS = {
  codex: {
    src: "/brands/openai.svg",
    name: "OpenAI",
  },
  antigravity: {
    src: "/brands/antigravity.svg",
    name: "Antigravity",
  },
  claude: {
    src: "/brands/claude.svg",
    name: "Claude",
  },
};

const ICON_PATHS = {
  chevron: "m6 9 6 6 6-6",
  folder:
    "M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2Z",
  refresh:
    "M20 7v5h-5 M4 17v-5h5 M6.1 7a7 7 0 0 1 11.6-2L20 8 M4 16l2.3 3A7 7 0 0 0 18 17",
  trash:
    "M3 6h18 M9 6V3h6v3 M5 6l1 15h12l1-15 M10 10v7 M14 10v7",
  layers:
    "m12 3 10 5-10 5L2 8Z M2 12l10 5 10-5 M2 16l10 5 10-5",
  paperclip:
    "m9 17 8-8a3 3 0 0 0-4-4L4 14a5 5 0 0 0 7 7l9-9 M7 15l8-8",
  send:
    "m22 2-7 20-4-9-9-4 20-7Z M22 2 11 13",
  stop: "M6 6h12v12H6Z",
  close: "m6 6 12 12 M18 6 6 18",
  spark:
    "m12 3 2.5 6.5L21 12l-6.5 2.5L12 21l-2.5-6.5L3 12l6.5-2.5Z",
};

export function Icon({ name, size = 16 }) {
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      <path d={ICON_PATHS[name] || ICON_PATHS.spark} />
    </svg>
  );
}

export function Brand({ agentId, brandKey }) {
  const key = brandKey || agentId;
  const brand = BRANDS[key];

  return brand ? (
    <img src={brand.src} alt={brand.name} />
  ) : (
    <Icon name="spark" size={16} />
  );
}

function CompactSelect({
  label,
  value,
  onChange,
  icon,
  disabled = false,
  children,
}) {
  return (
    <label className="compact-field">
      <span className="compact-label">{label}</span>

      <span className="compact-select-wrap">
        <span className="compact-leading-icon">
          {icon}
        </span>

        <select
          value={value}
          onChange={(event) => onChange?.(event.target.value)}
          disabled={disabled}
        >
          {children}
        </select>

        <span className="compact-chevron">
          <Icon name="chevron" size={12} />
        </span>
      </span>
    </label>
  );
}

export default function CompactChatToolbar({
  agents = AGENTS,

  agentId = "codex",
  onAgentChange,

  modelId = "",
  models = [],
  onModelChange,

  effort = "",
  efforts = [],
  effortSupported = false,
  onEffortChange,

  projectId = "",
  projects = [],
  onProjectChange,

  busy = false,
  onRefresh,
  onDelete,
}) {
  return (
    <header
      className="compact-toolbar"
      aria-label="Chat configuration"
    >
      <CompactSelect
        label="Agent"
        value={agentId}
        onChange={onAgentChange}
        disabled={!onAgentChange || busy}
        icon={<Brand agentId={agentId} />}
      >
        {agents.map((agent) => (
          <option key={agent.id} value={agent.id}>
            {agent.name}
          </option>
        ))}
      </CompactSelect>

      <CompactSelect
        label="Provider / Model"
        value={modelId}
        onChange={onModelChange}
        disabled={!onModelChange || busy}
        icon={<Brand agentId={agentId} />}
      >
        <option value="">Provider default</option>

        {models.map((model) => (
          <option key={model.id} value={model.id}>
            {[model.providerLabel, model.name]
              .filter(Boolean)
              .join(" / ")}
          </option>
        ))}
      </CompactSelect>

      <CompactSelect
        label="Version / Tier"
        value={effort}
        onChange={onEffortChange}
        disabled={!effortSupported || !onEffortChange || busy}
        icon={<Icon name="layers" size={16} />}
      >
        <option value="">Default</option>

        {efforts.map((item) => (
          <option key={item.value} value={item.value}>
            {item.label}
          </option>
        ))}
      </CompactSelect>

      <div className="compact-project-card">
        <CompactSelect
          label="Project"
          value={projectId}
          onChange={onProjectChange}
          disabled={!onProjectChange || busy}
          icon={<Icon name="folder" size={16} />}
        >
          <option value="">Select project</option>

          {projects.map((project) => (
            <option key={project.id} value={project.id}>
              {project.name}
            </option>
          ))}
        </CompactSelect>

        <button
          type="button"
          className="compact-action"
          aria-label="Refresh session"
          title="Refresh session"
          onClick={onRefresh}
          disabled={!onRefresh || busy}
        >
          <Icon name="refresh" size={16} />
        </button>

        <button
          type="button"
          className="compact-action compact-action--delete"
          aria-label="Delete conversation"
          title="Delete conversation"
          onClick={onDelete}
          disabled={!onDelete || busy}
        >
          <Icon name="trash" size={16} />
        </button>
      </div>
    </header>
  );
}
