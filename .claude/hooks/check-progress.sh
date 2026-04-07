#!/bin/bash

# 마지막 커밋에 코드 변경이 있는데 progress.md가 포함 안 됐으면 경고
LAST_COMMIT_FILES=$(git diff --name-only HEAD~1 HEAD 2>/dev/null)
CODE_IN_COMMIT=$(echo "$LAST_COMMIT_FILES" | grep -v "^docs/" | grep -v "^CLAUDE.md" | grep -v "^\.claude/" | head -1)
DOCS_IN_COMMIT=$(echo "$LAST_COMMIT_FILES" | grep "docs/tracking/progress.md" | head -1)

CODE_UNSTAGED=$(git diff --name-only 2>/dev/null | grep -v "^docs/" | grep -v "^CLAUDE.md" | grep -v "^\.claude/" | head -1)
DOCS_UNSTAGED=$(git diff --name-only 2>/dev/null | grep "docs/tracking/progress.md" | head -1)
DOCS_STAGED=$(git diff --cached --name-only 2>/dev/null | grep "docs/tracking/progress.md" | head -1)

NEED_UPDATE=false

if [ -n "$CODE_IN_COMMIT" ] && [ -z "$DOCS_IN_COMMIT" ]; then
  NEED_UPDATE=true
fi

if [ -n "$CODE_UNSTAGED" ] && [ -z "$DOCS_UNSTAGED" ] && [ -z "$DOCS_STAGED" ]; then
  NEED_UPDATE=true
fi

if [ "$NEED_UPDATE" = true ]; then
  echo "⚠️ 코드를 변경했지만 docs/tracking/progress.md를 업데이트하지 않았습니다."
  echo "progress.md를 업데이트하고 git add docs/ && git commit -m 'docs: update progress' && git push 해주세요."
fi
