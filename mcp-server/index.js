#!/usr/bin/env node

import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { StdioServerTransport } from "@modelcontextprotocol/sdk/server/stdio.js";
import { z } from "zod";
import fs from "fs/promises";
import path from "path";
import { execSync } from "child_process";

// ============================================================
// 설정 — GridSlide 프로젝트용
// ============================================================

const REPO_ROOT = process.env.REPO_ROOT || "/Users/donghoon/buono_together/project-ns/GridSlide";
const DOCS_DIR = path.join(REPO_ROOT, "docs");

// PM 쓰기 허용 경로
const WRITABLE_DIRS = ["context", "product", "patches"];

const SERVER_NAME = "gridslide-docs";

// Single-Call Context Loading — project_status()에서 읽을 파일 목록
const STATUS_FILES = [
  { label: "PM 컨텍스트",        path: "context/PM-CONTEXT.md" },
  { label: "활성 패치 추적",      path: "context/active-patches.md" },
  { label: "Dev 진행 상황",       path: "tracking/progress.md" },
  { label: "기술 의사결정 로그",   path: "tracking/decisions.md" },
];

// Structure Only, No Content — Unity 프로젝트 소스 디렉토리
// ⚠️ Unity는 Assets/Scripts/ 하위가 소스 코드
const STRUCTURE_DIRS = ["Assets/Scripts"];

// Unity 프로젝트 제외 패턴
const STRUCTURE_IGNORE = [
  "node_modules", ".git", "Library", "Temp", "Logs", "obj",
  "Builds", "Build", "UserSettings", "MemoryCaptures",
  ".vs", ".vscode", ".idea",
  ".cache", "__pycache__", ".env", ".DS_Store",
  "TextMesh Pro",
];

// ============================================================
// Git 자동화
// ============================================================

let lastPullTime = null;

function gitExec(command) {
  try {
    return execSync(command, {
      cwd: REPO_ROOT,
      encoding: "utf-8",
      stdio: ["pipe", "pipe", "pipe"],
      timeout: 30000,
    }).trim();
  } catch (error) {
    const stderr = error.stderr?.toString().trim();
    // git push/pull은 정상 출력도 stderr로 보냄 — exit code 0이면 성공
    if (error.status === 0 && stderr) {
      return stderr;
    }
    console.error(`Git error: ${stderr || error.message}`);
    return null;
  }
}

function gitPull() {
  const result = gitExec("git pull --rebase origin main");
  if (result) lastPullTime = new Date().toISOString();
  console.error(`[git pull] ${result || "failed"}`);
  return result;
}

function gitCommitAndPush(filePaths, message) {
  const paths = Array.isArray(filePaths) ? filePaths : [filePaths];

  for (const filePath of paths) {
    const relativePath = path.relative(REPO_ROOT, filePath);
    gitExec(`git add "${relativePath}"`);
  }

  const commitMsg = message || `docs: update ${paths.length} file(s)`;
  const commitResult = gitExec(`git commit -m "${commitMsg}"`);
  const commitHash = gitExec("git rev-parse --short HEAD");
  const pushResult = gitExec("git push origin main");
  console.error(`[git push] ${pushResult || "failed"}`);

  return {
    committed: !!commitResult,
    pushed: !!pushResult,
    commit: commitHash || null,
  };
}

// ============================================================
// 경로 유효성 검사
// ============================================================

function resolveDocsPath(inputPath) {
  const cleaned = inputPath.replace(/^docs\//, "");
  const resolved = path.resolve(DOCS_DIR, cleaned);
  if (!resolved.startsWith(DOCS_DIR)) {
    throw new Error(`경로가 /docs 범위를 벗어남: ${inputPath}`);
  }
  return resolved;
}

function isWritablePath(inputPath) {
  const cleaned = inputPath.replace(/^docs\//, "");
  const topDir = cleaned.split("/")[0];
  return WRITABLE_DIRS.includes(topDir);
}

// ============================================================
// 파일 트리 생성 유틸리티
// ============================================================

async function buildTree(dirPath, prefix = "", depth = 0, maxDepth = 4) {
  if (depth > maxDepth) return prefix + "  ...\n";

  let result = "";
  try {
    const entries = await fs.readdir(dirPath, { withFileTypes: true });
    const filtered = entries
      .filter((e) => !STRUCTURE_IGNORE.includes(e.name))
      .filter((e) => !e.name.startsWith("."))
      .sort((a, b) => {
        if (a.isDirectory() && !b.isDirectory()) return -1;
        if (!a.isDirectory() && b.isDirectory()) return 1;
        return a.name.localeCompare(b.name);
      });

    for (let i = 0; i < filtered.length; i++) {
      const entry = filtered[i];
      const isLast = i === filtered.length - 1;
      const connector = isLast ? "└── " : "├── ";
      const childPrefix = isLast ? "    " : "│   ";

      if (entry.isDirectory()) {
        result += `${prefix}${connector}${entry.name}/\n`;
        result += await buildTree(
          path.join(dirPath, entry.name),
          prefix + childPrefix,
          depth + 1,
          maxDepth
        );
      } else {
        result += `${prefix}${connector}${entry.name}\n`;
      }
    }
  } catch {
    // 접근 불가한 디렉토리 무시
  }
  return result;
}

// ============================================================
// MCP 서버 정의
// ============================================================

const server = new McpServer({
  name: SERVER_NAME,
  version: "1.3.0",
});

// --- project_status ---
server.tool(
  "project_status",
  "세션 시작 시 전체 프로젝트 컨텍스트를 한 번에 로드. PM 상태 + 활성 작업 + Dev 진행.",
  {},
  async () => {
    try {
      gitPull();
      let content = "";
      for (const file of STATUS_FILES) {
        content += `\n\n---\n\n# ${file.label}\n\n`;
        try {
          content += await fs.readFile(path.join(DOCS_DIR, file.path), "utf-8");
        } catch {
          content += `(${file.path} 파일 없음)\n`;
        }
      }
      return { content: [{ type: "text", text: content.trim() }] };
    } catch (error) {
      return { content: [{ type: "text", text: `오류: ${error.message}` }] };
    }
  }
);

// --- docs_read ---
server.tool(
  "docs_read",
  "로컬 /docs에서 파일을 읽습니다. fresh=true면 읽기 전 git pull 수행.",
  {
    path: z.string().describe("docs/ 이하 경로"),
    fresh: z.boolean().default(false).describe("true면 읽기 전 git pull"),
  },
  async ({ path: inputPath, fresh }) => {
    try {
      if (fresh) gitPull();
      const fullPath = resolveDocsPath(inputPath);
      const content = await fs.readFile(fullPath, "utf-8");
      return { content: [{ type: "text", text: content }] };
    } catch (error) {
      return { content: [{ type: "text", text: `읽기 실패: ${error.message}` }] };
    }
  }
);

// --- docs_list ---
server.tool(
  "docs_list",
  "/docs 하위 디렉토리의 파일 목록.",
  {
    directory: z.string().default("").describe("docs/ 이하 디렉토리"),
  },
  async ({ directory }) => {
    try {
      const targetDir = directory ? resolveDocsPath(directory) : DOCS_DIR;
      const entries = await fs.readdir(targetDir, { withFileTypes: true });
      const listing = entries
        .filter((e) => !e.name.startsWith("."))
        .map((e) => (e.isDirectory() ? `📁 ${e.name}` : `📄 ${e.name}`))
        .join("\n");
      return { content: [{ type: "text", text: listing || "(빈 디렉토리)" }] };
    } catch (error) {
      return { content: [{ type: "text", text: `목록 조회 실패: ${error.message}` }] };
    }
  }
);

// --- docs_write ---
server.tool(
  "docs_write",
  "/docs에 파일 생성/업데이트. PM 쓰기 가능 경로만 허용.",
  {
    path: z.string().describe("docs/ 이하 경로"),
    content: z.string().describe("파일 내용"),
    message: z.string().optional().describe("커밋 메시지"),
  },
  async ({ path: inputPath, content, message }) => {
    try {
      if (!isWritablePath(inputPath)) {
        return {
          content: [{ type: "text", text: `⛔ 쓰기 거부: '${inputPath}'는 PM 쓰기 허용 경로(${WRITABLE_DIRS.join(", ")})가 아닙니다.` }],
        };
      }
      gitPull();
      const fullPath = resolveDocsPath(inputPath);
      const cleanPath = inputPath.replace(/^docs\//, "");
      await fs.mkdir(path.dirname(fullPath), { recursive: true });
      await fs.writeFile(fullPath, content, "utf-8");
      const commitMessage = message || `docs: update ${cleanPath}`;
      const gitResult = gitCommitAndPush(fullPath, commitMessage);

      if (gitResult.pushed) {
        return {
          content: [{ type: "text", text: `✅ 저장 + push 완료: ${cleanPath}\n커밋: ${gitResult.commit}\n메시지: ${commitMessage}` }],
        };
      } else {
        return {
          content: [{ type: "text", text: `⚠️ 로컬 저장 완료, push 실패: ${cleanPath}\n커밋: ${gitResult.commit || "(없음)"}\n원격 레포에 반영되지 않았습니다.` }],
        };
      }
    } catch (error) {
      return { content: [{ type: "text", text: `쓰기 실패: ${error.message}` }] };
    }
  }
);

// --- docs_write_batch ---
server.tool(
  "docs_write_batch",
  "여러 파일을 한 번에 저장 + 1 commit + 1 push.",
  {
    files: z.array(z.object({
      path: z.string().describe("docs/ 이하 경로"),
      content: z.string().describe("파일 내용"),
    })).describe("저장할 파일 목록"),
    message: z.string().optional().describe("커밋 메시지"),
  },
  async ({ files, message }) => {
    try {
      const forbidden = files.filter((f) => !isWritablePath(f.path));
      if (forbidden.length > 0) {
        return {
          content: [{ type: "text", text: `⛔ 쓰기 거부: ${forbidden.map((f) => f.path).join(", ")}는 PM 쓰기 허용 경로가 아닙니다.` }],
        };
      }
      gitPull();
      const fullPaths = [];
      for (const file of files) {
        const fullPath = resolveDocsPath(file.path);
        await fs.mkdir(path.dirname(fullPath), { recursive: true });
        await fs.writeFile(fullPath, file.content, "utf-8");
        fullPaths.push(fullPath);
      }
      const cleanPaths = files.map((f) => f.path.replace(/^docs\//, ""));
      const commitMessage = message || `docs: batch update ${cleanPaths.join(", ")}`;
      const gitResult = gitCommitAndPush(fullPaths, commitMessage);

      if (gitResult.pushed) {
        return {
          content: [{ type: "text", text: `✅ 일괄 저장 + push 완료 (${files.length}개 파일)\n커밋: ${gitResult.commit}\n파일: ${cleanPaths.join(", ")}` }],
        };
      } else {
        return {
          content: [{ type: "text", text: `⚠️ 로컬 일괄 저장 완료, push 실패 (${files.length}개 파일)\n파일: ${cleanPaths.join(", ")}` }],
        };
      }
    } catch (error) {
      return { content: [{ type: "text", text: `일괄 쓰기 실패: ${error.message}` }] };
    }
  }
);

// --- project_structure ---
server.tool(
  "project_structure",
  "프로젝트 소스 코드의 파일/디렉토리 트리를 반환. 코드 내용은 미포함.",
  {
    directory: z.string().optional().describe("특정 소스 디렉토리만 조회 (예: 'Assets/Scripts/Core')"),
    depth: z.number().default(4).describe("트리 깊이 제한 (기본: 4)"),
  },
  async ({ directory, depth }) => {
    try {
      let result = "";
      if (directory) {
        const targetPath = path.resolve(REPO_ROOT, directory);
        if (!targetPath.startsWith(REPO_ROOT)) {
          return { content: [{ type: "text", text: `⛔ 경로가 프로젝트 범위를 벗어남: ${directory}` }] };
        }
        try {
          await fs.access(targetPath);
          result = `${directory}/\n`;
          result += await buildTree(targetPath, "", 0, depth);
        } catch {
          return { content: [{ type: "text", text: `디렉토리 없음: ${directory}` }] };
        }
      } else {
        for (const dir of STRUCTURE_DIRS) {
          const dirPath = path.join(REPO_ROOT, dir);
          try {
            await fs.access(dirPath);
            result += `${dir}/\n`;
            result += await buildTree(dirPath, "", 0, depth);
            result += "\n";
          } catch {
            // 존재하지 않는 디렉토리 건너뜀
          }
        }
      }
      if (!result.trim()) {
        return {
          content: [{ type: "text", text: `소스 디렉토리를 찾을 수 없습니다.\n현재 설정: ${STRUCTURE_DIRS.join(", ")}` }],
        };
      }
      return { content: [{ type: "text", text: `📂 프로젝트 구조 (트리만, 코드 내용 미포함)\n\n${result}` }] };
    } catch (error) {
      return { content: [{ type: "text", text: `구조 조회 실패: ${error.message}` }] };
    }
  }
);

// ============================================================
// 서버 시작
// ============================================================

async function main() {
  console.error(`[startup] REPO_ROOT: ${REPO_ROOT}`);
  console.error(`[startup] DOCS_DIR: ${DOCS_DIR}`);
  console.error(`[startup] STATUS_FILES: ${STATUS_FILES.map((f) => f.path).join(", ")}`);
  console.error(`[startup] STRUCTURE_DIRS: ${STRUCTURE_DIRS.join(", ")}`);
  gitPull();

  const transport = new StdioServerTransport();
  await server.connect(transport);
  console.error(`[startup] ${SERVER_NAME} MCP server running (v1.3)`);
}

main().catch(console.error);
