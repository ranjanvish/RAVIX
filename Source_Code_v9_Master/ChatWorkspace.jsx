import { useRef, useEffect } from "react";
import "./ChatWorkspace.css";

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
  copy:
    "M9 9h11v12H9Z M15 9V3H3v12h6",
  like:
    "M7 10v11H3V10Z M7 10l5-8 2 1v6h6l1 2-3 10H7",
  dislike:
    "M7 14V3H3v11Z M7 14l5 8 2-1v-6h6l1-2-3-10H7",
  more:
    "M5 12h.01 M12 12h.01 M19 12h.01",
  spark:
    "m12 3 2.5 6.5L21 12l-6.5 2.5L12 21l-2.5-6.5L3 12l6.5-2.5Z",
};

function Icon({ name, size = 20 }) {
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

function Brand({ agentId, brandKey, avatar = false }) {
  const key = brandKey || agentId;
  const brand = BRANDS[key];

  return (
    <span
      className={
        avatar
          ? `cw-avatar cw-avatar--${key}`
          : "cw-brand"
      }
    >
      {brand ? (
        <img src={brand.src} alt={brand.name} />
      ) : (
        <Icon name="spark" />
      )}
    </span>
  );
}

function SelectField({
  label,
  value,
  onChange,
  children,
  icon,
  disabled = false,
}) {
  return (
    <label className="compact-field">
      <span className="compact-label">{label}</span>

      <span className="compact-select-wrap">
        <span className="compact-leading-icon">{icon}</span>
        <select
          value={value}
          disabled={disabled}
          onChange={(event) => onChange?.(event.target.value)}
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

function Attachment({ file, onRemove }) {
  return (
    <div className="cw-attachment">
      {file.previewUrl ? (
        <img
          className="cw-file-preview"
          src={file.previewUrl}
          alt=""
        />
      ) : (
        <span className="cw-file-preview cw-file-placeholder">
          <Icon name="paperclip" />
        </span>
      )}

      <div className="cw-file-info">
        <span className="cw-file-name" title={file.name}>{file.name}</span>
        <span className="cw-file-meta">
          {file.meta || "Attached file"}
        </span>
      </div>

      {onRemove && (
        <button
          type="button"
          className="cw-icon-button cw-icon-button--plain"
          aria-label={`Remove ${file.name}`}
          onClick={onRemove}
        >
          <Icon name="close" size={18} />
        </button>
      )}
    </div>
  );
}

export default function ChatWorkspace({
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

  messages = [],
  draft = "",
  onDraftChange,
  attachments = [],
  onFiles,
  onRemoveAttachment,

  busy = false,
  runStatus = null,
  error = "",

  onSend,
  onStop,
  onPickPath,
  onRefresh,
  onDelete,
  onCopy,
  onFeedback,
  onMore,
}) {
  const fileInput = useRef(null);
  const historyRef = useRef(null);
  const isNearBottomRef = useRef(true);

  // Intelligent auto-scroll: follow new messages only when already near bottom
  const handleScroll = () => {
    if (!historyRef.current) return;
    const { scrollTop, scrollHeight, clientHeight } = historyRef.current;
    isNearBottomRef.current = scrollHeight - scrollTop - clientHeight < 100;
  };

  useEffect(() => {
    if (isNearBottomRef.current && historyRef.current) {
      historyRef.current.scrollTop = historyRef.current.scrollHeight;
    }
  }, [messages, runStatus]);

  // Determine provider brand for the Model selector leading icon
  const selectedModel = models.find((m) => m.id === modelId);
  const modelProviderKey =
    selectedModel?.providerKey ||
    (selectedModel?.id?.startsWith("gemini")
      ? "antigravity"
      : selectedModel?.id?.startsWith("claude")
      ? "claude"
      : selectedModel?.id?.startsWith("gpt")
      ? "codex"
      : agentId);

  const canSend =
    !busy &&
    Boolean(onSend) &&
    (draft.trim().length > 0 || attachments.length > 0);

  function submit(event) {
    event.preventDefault();
    if (canSend) onSend();
  }

  function handleKeyDown(event) {
    if (
      event.key === "Enter" &&
      !event.shiftKey &&
      !event.nativeEvent.isComposing
    ) {
      event.preventDefault();
      if (canSend) onSend();
    }
  }

  return (
    <section className="cw-shell" aria-label="AI chat workspace">
      <header className="compact-toolbar" aria-label="Chat configuration">
        <SelectField
          label="Agent"
          value={agentId}
          onChange={onAgentChange}
          disabled={!onAgentChange || busy}
          icon={<Brand agentId={agentId} />}
        >
          {AGENTS.map((agent) => (
            <option key={agent.id} value={agent.id}>
              {agent.name}
            </option>
          ))}
        </SelectField>

        <SelectField
          label="Provider / Model"
          value={modelId}
          onChange={onModelChange}
          disabled={!onModelChange || busy}
          icon={<Brand brandKey={modelProviderKey} />}
        >
          <option value="">Provider default</option>
          {models.map((model) => (
            <option key={model.id} value={model.id}>
              {[model.providerLabel, model.name]
                .filter(Boolean)
                .join(" / ")}
            </option>
          ))}
        </SelectField>

        <SelectField
          label="Version / Tier"
          value={effort}
          onChange={onEffortChange}
          disabled={!effortSupported || !onEffortChange || busy}
          icon={<Icon name="layers" size={16} />}
        >
          <option value="">
            {effortSupported ? "Provider default" : "Default"}
          </option>
          {efforts.map((item) => (
            <option key={item.value} value={item.value}>
              {item.label}
            </option>
          ))}
        </SelectField>

        <div className="compact-project-card">
          <SelectField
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
          </SelectField>

          <button
            type="button"
            className="compact-action"
            aria-label="Refresh session"
            onClick={onRefresh}
            disabled={!onRefresh || busy}
            title="Refresh session and models"
          >
            <Icon name="refresh" size={16} />
          </button>

          <button
            type="button"
            className="compact-action compact-action--delete"
            aria-label="Delete conversation"
            onClick={onDelete}
            disabled={!onDelete || busy}
            title="Clear chat and session"
          >
            <Icon name="trash" size={16} />
          </button>
        </div>
      </header>

      <main className="cw-chat">
        <div
          ref={historyRef}
          onScroll={handleScroll}
          className="cw-history"
          role="log"
          aria-label="Conversation"
          aria-live="polite"
          aria-relevant="additions"
        >
          {runStatus && (
            <article className="cw-message">
              <span className="cw-avatar cw-avatar--agent">
                <Icon name="spark" size={25} />
              </span>

              <div className="cw-message-body">
                <div className="cw-message-heading">
                  <strong>Agent</strong>
                  <span>{runStatus.time || "Just now"}</span>
                </div>

                <div className="cw-status-card">
                  {runStatus.running && (
                    <span className="cw-spinner" aria-hidden="true" />
                  )}
                  <span>{runStatus.title}</span>
                </div>

                {runStatus.detail && (
                  <div className="cw-status-card">
                    <span className="cw-status-symbol">
                      <Icon name="layers" size={24} />
                    </span>
                    <span>{runStatus.detail}</span>
                  </div>
                )}
              </div>
            </article>
          )}

          {messages.map((message) => {
            const user = message.role === "user";
            const system = message.role === "system";

            return (
              <article
                key={message.id}
                className={`cw-message ${
                  user ? "cw-message--user" : ""
                }`}
              >
                {user ? (
                  <span className="cw-avatar cw-avatar--user">
                    {message.initials || "JS"}
                  </span>
                ) : system ? (
                  <span className="cw-avatar cw-avatar--agent">
                    <Icon name="spark" />
                  </span>
                ) : (
                  <Brand agentId={message.agentId || agentId} avatar />
                )}

                <div className="cw-message-body">
                  <div className="cw-message-heading">
                    <strong>
                      {user ? "You" : system ? "Agent" : "Assistant"}
                    </strong>
                    <span>{message.time}</span>
                  </div>

                  <div className="cw-bubble">
                    {message.content}

                    {!user && !system &&
                      (onCopy || onFeedback || onMore) && (
                      <div className="cw-message-actions">
                        {onCopy && (
                          <button
                            type="button"
                            aria-label="Copy message"
                            title="Copy message"
                            onClick={() => onCopy(message)}
                          >
                            <Icon name="copy" size={17} />
                          </button>
                        )}

                        {onFeedback && (
                          <>
                            <button
                              type="button"
                              aria-label="Helpful response"
                              title="Helpful response"
                              onClick={() =>
                                onFeedback(message.id, "up")
                              }
                            >
                              <Icon name="like" size={17} />
                            </button>
                            <button
                              type="button"
                              aria-label="Unhelpful response"
                              title="Unhelpful response"
                              onClick={() =>
                                onFeedback(message.id, "down")
                              }
                            >
                              <Icon name="dislike" size={17} />
                            </button>
                          </>
                        )}

                        {onMore && (
                          <button
                            type="button"
                            aria-label="More message actions"
                            title="More message actions"
                            onClick={() => onMore(message)}
                          >
                            <Icon name="more" size={17} />
                          </button>
                        )}
                      </div>
                    )}
                  </div>

                  {message.attachments?.map((file) => (
                    <Attachment key={file.id || file.path || file.name} file={file} />
                  ))}
                </div>
              </article>
            );
          })}

          {error && (
            <div className="cw-error" role="alert">
              {error}
            </div>
          )}
        </div>

        <form className="cw-composer" onSubmit={submit}>
          {attachments.length > 0 && (
            <div className="cw-pending-files">
              {attachments.map((file) => (
                <Attachment
                  key={file.id || file.name}
                  file={file}
                  onRemove={
                    onRemoveAttachment
                      ? () => onRemoveAttachment(file.id || file.name)
                      : undefined
                  }
                />
              ))}
            </div>
          )}

          <textarea
            aria-label="Message"
            placeholder="अपना message यहाँ लिखें..."
            value={draft}
            onChange={(event) => onDraftChange?.(event.target.value)}
            onKeyDown={handleKeyDown}
            rows={2}
          />

          <div className="cw-composer-footer">
            <div className="cw-composer-tools">
              <input
                ref={fileInput}
                type="file"
                multiple
                hidden
                onChange={(event) => {
                  const files = Array.from(event.target.files || []);
                  if (files.length) onFiles?.(files);
                  event.target.value = "";
                }}
              />

              <button
                type="button"
                className="cw-tool-button"
                disabled={!onFiles}
                onClick={() => fileInput.current?.click()}
                title="Attach files"
              >
                <Icon name="paperclip" size={22} />
                Files
              </button>

              <button
                type="button"
                className="cw-tool-button"
                disabled={!onPickPath}
                onClick={onPickPath}
                title="Paste absolute file path"
              >
                <Icon name="folder" size={22} />
                Path
              </button>

              <button
                type="button"
                className="cw-tool-button"
                disabled={!busy || !onStop}
                onClick={onStop}
                title="Stop generation"
              >
                <Icon name="stop" size={18} />
                Stop
              </button>
            </div>

            <button
              type="submit"
              className="cw-send-button"
              disabled={!canSend}
            >
              <Icon name="send" size={25} />
              Send
            </button>
          </div>
        </form>
      </main>
    </section>
  );
}