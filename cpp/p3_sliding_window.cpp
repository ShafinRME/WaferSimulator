#include <iostream>
#include <vector>
#include <deque>

// O(n) using a deque that keeps candidate indices in decreasing value order.
std::vector<int> maxInWindows(const std::vector<int>& nums, int k) {
    std::vector<int> result;
    std::deque<int> window;   // stores INDICES, front is always the current max's index

    for (int i = 0; i < (int)nums.size(); ++i) {
        // Drop indices that have fallen out of the window
        while (!window.empty() && window.front() <= i - k) {
            window.pop_front();
        }
        // Drop smaller values from the back -- they can never be the max
        // while nums[i] is still in the window
        while (!window.empty() && nums[window.back()] < nums[i]) {
            window.pop_back();
        }
        window.push_back(i);

        if (i >= k - 1) {
            result.push_back(nums[window.front()]);
        }
    }
    return result;
}

int main() {
    std::vector<int> nums = {1, 3, -1, -3, 5, 3, 6, 7};
    int k = 3;

    auto result = maxInWindows(nums, k);

    std::cout << "Array: ";
    for (int n : nums) std::cout << n << " ";
    std::cout << "\nWindow size " << k << ", max per window: ";
    for (int m : result) std::cout << m << " ";
    std::cout << "\n";
    return 0;
}
