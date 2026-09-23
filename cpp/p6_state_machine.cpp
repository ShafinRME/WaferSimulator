#include <iostream>
#include <map>
#include <vector>
#include <algorithm>
#include <string>

enum class ToolState { Idle, Running, Paused, Alarm };

std::string toString(ToolState s) {
    switch (s) {
        case ToolState::Idle:    return "Idle";
        case ToolState::Running: return "Running";
        case ToolState::Paused:  return "Paused";
        case ToolState::Alarm:   return "Alarm";
    }
    return "?";
}

class ToolStateMachine {
public:
    ToolStateMachine() : state_(ToolState::Idle) {
        allowed_[ToolState::Idle]    = {ToolState::Running};
        allowed_[ToolState::Running] = {ToolState::Paused, ToolState::Idle, ToolState::Alarm};
        allowed_[ToolState::Paused]  = {ToolState::Running, ToolState::Idle, ToolState::Alarm};
        allowed_[ToolState::Alarm]   = {ToolState::Idle};
    }

    ToolState state() const { return state_; }

    bool tryTransition(ToolState target) {
        const auto& options = allowed_[state_];
        if (std::find(options.begin(), options.end(), target) == options.end()) {
            return false;
        }
        std::cout << "  " << toString(state_) << " -> " << toString(target) << "\n";
        state_ = target;
        return true;
    }

private:
    ToolState state_;
    std::map<ToolState, std::vector<ToolState>> allowed_;
};

int main() {
    ToolStateMachine tool;

    auto attempt = [&tool](ToolState target) {
        bool ok = tool.tryTransition(target);
        if (!ok) std::cout << "  REJECTED: cannot go to " << toString(target) << " from " << toString(tool.state()) << "\n";
    };

    attempt(ToolState::Paused);   // illegal: idle -> paused
    attempt(ToolState::Running);  // legal
    attempt(ToolState::Alarm);    // legal
    attempt(ToolState::Running);  // illegal: alarm must reset first
    attempt(ToolState::Idle);     // legal: reset

    return 0;
}
