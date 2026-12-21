import { IdentityView } from "@/components/identity/IdentityView";
import { PersonalTokens } from "@/components/identity/PersonalTokens";
import { YourConnections } from "@/components/identity/YourConnections";

// 2026-08-25-4530: the route the app rail reaches, over p0503d's endpoint. Its
// own page rather than a system section: this is about the person reading the
// dashboard, not about a subsystem of the installation.
export default function IdentityPage() {
  // 2026-11-29-6a82: a signed-in person's own personal access tokens, below what their token carried.
  return (
    <IdentityView>
      <PersonalTokens />
      {/* 2026-12-20-7534d: the delegated connections the person holds, and the PoCs they allowed to read them. */}
      <YourConnections />
    </IdentityView>
  );
}
