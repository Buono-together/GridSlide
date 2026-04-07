# CLAUDE.md

## 작업 프로토콜 — 반드시 따를 것

### 작업 시작 전
- `docs/tracking/progress.md`를 읽고 현재 진행 상황 파악
- `docs/patches/`에서 관련 DR/패치 문서가 있으면 참조

### 작업 완료 후 (매 작업 단위마다)
1. **검증 기준 확인:**
   - 관련 DR/패치 문서에 "검증 기준" 섹션이 있으면, 각 항목을 직접 실행/확인
   - 통과하지 못한 항목이 있으면 먼저 수정 시도
   - 수정 불가능한 항목은 progress.md에 사유 기록
2. `docs/tracking/progress.md` 업데이트:
   - 완료한 작업을 "완료" 섹션으로 이동
   - 검증 상태 기록: ✅ 전체 통과 / ⚠️ 부분 통과 / — 기준 없음
   - 새로 발견한 이슈나 TODO를 "예정"에 추가
   - 요청자 컬럼에 누구의 요청인지 기록 (PM / 동훈 / Dev 자체)
3. PM/동훈 요청 없이 자체 판단으로 진행한 작업은
   "직접 처리한 변경" 섹션에 한 줄로 기록
4. 아키텍처 결정이 있었으면 `docs/tracking/decisions.md`에 기록
5. **docs 변경을 git commit + push:**
   ```
   git add docs/
   git commit -m "docs: update progress"
   git push
   ```

### /docs 디렉토리 쓰기 권한
- 쓰기 가능: `tracking/`, `design/`
- 읽기만: `context/`, `product/`, `patches/` (PM 영역)
